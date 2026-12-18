
using Employee.API.DTOs;
using Employee.API.Interfaces;
using Employee.API.Models;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;

namespace Employee.API.Publishers
{
    public class EmployeeCreatedPublisher : IEmployeeCreatedPublisher
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmployeeCreatedPublisher> _logger;
        private readonly IHostEnvironment? _hostEnvironment;

        public EmployeeCreatedPublisher(
            IConfiguration configuration,
            ILogger<EmployeeCreatedPublisher> logger,
            IHostEnvironment? hostEnvironment = null)
        {
            _configuration = configuration;
            _logger = logger;
            _hostEnvironment = hostEnvironment;
        }

        public async Task PublishAsync(NotificationMessage message)
        {
            var factory = CreateConnectionFactory();
            if (factory == null)
            {
                _logger.LogWarning(
                    "RabbitMQ is not configured for Environment={Environment}. Skipping notification publish for Employee ID: {EmployeeId}.",
                    _hostEnvironment?.EnvironmentName ?? "Production",
                    message.EmployeeId);
                return;
            }

            await using var connection =
                await factory.CreateConnectionAsync();

            await using var channel =
                await connection.CreateChannelAsync();

            await channel.QueueDeclareAsync(
                queue: "employee_created_queue",
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null);

            var json = JsonSerializer.Serialize(message);
            var body = Encoding.UTF8.GetBytes(json);

            var properties = new BasicProperties
            {
                Persistent = true
            };

            await channel.BasicPublishAsync(
                exchange: "",
                routingKey: "employee_created_queue",
                mandatory: false,
                basicProperties: properties,
                body: body);

            _logger.LogInformation(
                "Employee notification published. Employee ID: {EmployeeId}",
                message.EmployeeId);
        }

        private ConnectionFactory? CreateConnectionFactory()
        {
            var settings = _configuration.GetSection("RabbitMQ");
            var rawUri = settings["Uri"]
                ?? settings["Url"]
                ?? settings["ConnectionString"]
                ?? _configuration.GetConnectionString("RabbitMQ");

            if (!string.IsNullOrWhiteSpace(rawUri))
            {
                if (!Uri.TryCreate(rawUri.Trim(), UriKind.Absolute, out var uri) ||
                    (!string.Equals(uri.Scheme, "amqp", StringComparison.OrdinalIgnoreCase) &&
                     !string.Equals(uri.Scheme, "amqps", StringComparison.OrdinalIgnoreCase)))
                {
                    _logger.LogError(
                        "Configured RabbitMQ URI has an invalid format. Expected amqp:// or amqps:// scheme.");
                    return null;
                }

                return new ConnectionFactory
                {
                    Uri = uri,
                    RequestedConnectionTimeout = TimeSpan.FromSeconds(15)
                };
            }

            var hostName = settings["HostName"];
            var isDevelopment = _hostEnvironment?.IsDevelopment() ?? false;

            if (string.IsNullOrWhiteSpace(hostName))
            {
                if (!isDevelopment)
                {
                    return null;
                }

                hostName = "localhost";
            }

            var port = settings.GetValue<int>("Port", 5672);
            var useSsl = settings.GetValue<bool>("UseSsl") || port == 5671;

            var factory = new ConnectionFactory
            {
                HostName = hostName.Trim(),
                Port = port,
                UserName = settings["UserName"] ?? "guest",
                Password = settings["Password"] ?? "guest",
                VirtualHost = settings["VirtualHost"] ?? "/",
                RequestedConnectionTimeout = TimeSpan.FromSeconds(15)
            };

            if (useSsl)
            {
                factory.Ssl = new SslOption
                {
                    Enabled = true,
                    ServerName = hostName.Trim()
                };
            }

            return factory;
        }
    }
}
