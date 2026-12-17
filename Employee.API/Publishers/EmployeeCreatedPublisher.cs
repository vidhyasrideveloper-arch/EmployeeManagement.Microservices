
using Employee.API.DTOs;
using Employee.API.Interfaces;
using Employee.API.Models;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;

namespace Employee.API.Publishers
{
    public class EmployeeCreatedPublisher : IEmployeeCreatedPublisher
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmployeeCreatedPublisher> _logger;

        public EmployeeCreatedPublisher(
            IConfiguration configuration,
            ILogger<EmployeeCreatedPublisher> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task PublishAsync(NotificationMessage message)
        {
            var settings = _configuration.GetSection("RabbitMQ");

            var factory = new ConnectionFactory
            {
                HostName = settings["HostName"] ?? "localhost",
                Port = settings.GetValue<int>("Port", 5672),
                UserName = settings["UserName"] ?? "guest",
                Password = settings["Password"] ?? "guest",
                VirtualHost = settings["VirtualHost"] ?? "/"
            };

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
    }
}
