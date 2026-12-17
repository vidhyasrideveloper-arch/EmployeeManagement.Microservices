
using Notification.API.Interfaces;
using System.Net;
using System.Net.Mail;

namespace Notification.API.Services
{
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailService> _logger;

        public EmailService(
            IConfiguration configuration,
            ILogger<EmailService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task SendEmailAsync(
            string toEmail,
            string subject,
            string message)
        {
            var smtpHost =
                _configuration["EmailSettings:SmtpHost"];

            var smtpPort =
                _configuration.GetValue<int>(
                    "EmailSettings:SmtpPort");

            var senderEmail =
                _configuration["EmailSettings:SenderEmail"];

            var password =
                _configuration["EmailSettings:Password"];

            if (string.IsNullOrWhiteSpace(smtpHost) ||
                smtpPort <= 0 ||
                string.IsNullOrWhiteSpace(senderEmail) ||
                string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException(
                    "Email SMTP configuration is missing.");
            }

            using var smtpClient = new SmtpClient(
                smtpHost, smtpPort)
            {
                Credentials = new NetworkCredential(
                    senderEmail, password),

                EnableSsl = true,
                DeliveryMethod = SmtpDeliveryMethod.Network
            };

            using var mailMessage = new MailMessage
            {
                From = new MailAddress(senderEmail),
                Subject = subject,
                Body = message,
                IsBodyHtml = false
            };

            mailMessage.To.Add(toEmail);

            await smtpClient.SendMailAsync(mailMessage);

            _logger.LogInformation(
                "Email sent successfully to {Email}",
                toEmail);
        }
    }
}
