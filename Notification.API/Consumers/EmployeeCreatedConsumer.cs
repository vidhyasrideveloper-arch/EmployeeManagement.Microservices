
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Notification.API.Models;
using Notification.API.Interfaces;

namespace Notification.API.Consumers
{
    public class EmployeeCreatedConsumer : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmployeeCreatedConsumer> _logger;

        public EmployeeCreatedConsumer(
            IServiceScopeFactory scopeFactory,
            IConfiguration configuration,
            ILogger<EmployeeCreatedConsumer> logger)
        {
            _scopeFactory = scopeFactory;
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(
            CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                IConnection? connection = null;
                IChannel? channel = null;

                try
                {
                    var settings = _configuration.GetSection("RabbitMQ");
                    var factory = new ConnectionFactory
                    {
                        HostName = settings["HostName"] ?? "localhost",
                        Port = settings.GetValue<int>("Port", 5672),
                        UserName = settings["UserName"] ?? "guest",
                        Password = settings["Password"] ?? "guest",
                        VirtualHost = settings["VirtualHost"] ?? "/",
                        AutomaticRecoveryEnabled = true
                    };


                    connection =
                        await factory.CreateConnectionAsync(stoppingToken);

                    var activeChannel =
                        await connection.CreateChannelAsync(
                            cancellationToken: stoppingToken);

                    channel = activeChannel;

                    await activeChannel.QueueDeclareAsync(
                        queue: "employee_created_queue",
                        durable: true,
                        exclusive: false,
                        autoDelete: false,
                        arguments: null,
                        cancellationToken: stoppingToken);

                    var consumer =
                        new AsyncEventingBasicConsumer(activeChannel);

                    consumer.ReceivedAsync += async (sender, args) =>
                    {
                        try
                        {
                            var body = args.Body.ToArray();

                            var json = Encoding.UTF8.GetString(body);

                            var employee =
                                JsonSerializer.Deserialize<NotificationMessage>(
                                    json);

                            if (employee == null ||
                                string.IsNullOrWhiteSpace(employee.Email) ||
                                string.IsNullOrWhiteSpace(employee.Subject) ||
                                string.IsNullOrWhiteSpace(employee.Message))
                            {
                                throw new InvalidOperationException(
                                    "Invalid notification message.");
                            }

                            using var scope = _scopeFactory.CreateScope();

                            var emailService =
                                scope.ServiceProvider.GetRequiredService<IEmailService>();

                            await emailService.SendEmailAsync(
                                employee.Email,
                                employee.Subject,
                                employee.Message);

                            await activeChannel.BasicAckAsync(
                                args.DeliveryTag, false);

                            _logger.LogInformation(
                                "Notification sent for Employee ID: {EmployeeId}",
                                employee.EmployeeId);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(
                                ex,
                                "Employee notification processing failed.");

                            await activeChannel.BasicNackAsync(
                                args.DeliveryTag,
                                false,
                                true);
                        }
                    };

                    await activeChannel.BasicConsumeAsync(
                        queue: "employee_created_queue",
                        autoAck: false,
                        consumer: consumer,
                        cancellationToken: stoppingToken);

                    _logger.LogInformation(
                        "RabbitMQ Employee Consumer started.");

                    await Task.Delay(
                        Timeout.Infinite,
                        stoppingToken);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    _logger.LogInformation(
                        "Notification consumer is stopping.");
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        ex,
                        "RabbitMQ connection unavailable. Retrying in 10 seconds...");
                }
                finally
                {
                    if (channel != null)
                    {
                        await channel.DisposeAsync();
                    }

                    if (connection != null)
                    {
                        await connection.DisposeAsync();
                    }
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }
}
