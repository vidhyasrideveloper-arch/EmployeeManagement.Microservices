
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
        private readonly IHostEnvironment? _hostEnvironment;

        public EmployeeCreatedConsumer(
            IServiceScopeFactory scopeFactory,
            IConfiguration configuration,
            ILogger<EmployeeCreatedConsumer> logger,
            IHostEnvironment? hostEnvironment = null)
        {
            _scopeFactory = scopeFactory;
            _configuration = configuration;
            _logger = logger;
            _hostEnvironment = hostEnvironment;
        }

        protected override async Task ExecuteAsync(
            CancellationToken stoppingToken)
        {
            var (factory, targetSummary) = CreateConnectionFactory();
            if (factory == null)
            {
                _logger.LogWarning(
                    "RabbitMQ is not configured for Environment={Environment}. Set RabbitMQ__Uri (or RabbitMQ__HostName, RabbitMQ__Port, RabbitMQ__UserName, RabbitMQ__Password, RabbitMQ__VirtualHost) to enable notifications. Consumer is idle.",
                    _hostEnvironment?.EnvironmentName ?? "Production");
                return;
            }

            var retryDelaySeconds = 10;

            while (!stoppingToken.IsCancellationRequested)
            {
                IConnection? connection = null;
                IChannel? channel = null;

                try
                {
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

                    retryDelaySeconds = 10;

                    _logger.LogInformation(
                        "RabbitMQ Employee Consumer started ({Target}).",
                        targetSummary);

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
                        "RabbitMQ connection unavailable ({Target}). Retrying in {RetrySeconds} seconds...",
                        targetSummary,
                        retryDelaySeconds);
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
                    await Task.Delay(TimeSpan.FromSeconds(retryDelaySeconds), stoppingToken);
                    retryDelaySeconds = Math.Min(retryDelaySeconds * 2, 60);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }

        private (ConnectionFactory? Factory, string TargetSummary) CreateConnectionFactory()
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
                    return (null, "invalid-uri");
                }

                var uriFactory = new ConnectionFactory
                {
                    Uri = uri,
                    AutomaticRecoveryEnabled = true,
                    RequestedConnectionTimeout = TimeSpan.FromSeconds(15)
                };

                var effectivePort = uri.Port > 0
                    ? uri.Port
                    : (string.Equals(uri.Scheme, "amqps", StringComparison.OrdinalIgnoreCase) ? 5671 : 5672);

                return (uriFactory, $"{uri.Host}:{effectivePort} (TLS={string.Equals(uri.Scheme, "amqps", StringComparison.OrdinalIgnoreCase)})");
            }

            var hostName = settings["HostName"];
            var isDevelopment = _hostEnvironment?.IsDevelopment() ?? false;

            if (string.IsNullOrWhiteSpace(hostName))
            {
                if (!isDevelopment)
                {
                    return (null, "unconfigured");
                }

                hostName = "localhost";
            }

            var port = settings.GetValue<int>("Port", 5672);
            var useSsl = settings.GetValue<bool>("UseSsl") || port == 5671;
            var virtualHost = settings["VirtualHost"] ?? "/";

            var hostFactory = new ConnectionFactory
            {
                HostName = hostName.Trim(),
                Port = port,
                UserName = settings["UserName"] ?? "guest",
                Password = settings["Password"] ?? "guest",
                VirtualHost = virtualHost,
                AutomaticRecoveryEnabled = true,
                RequestedConnectionTimeout = TimeSpan.FromSeconds(15)
            };

            if (useSsl)
            {
                hostFactory.Ssl = new SslOption
                {
                    Enabled = true,
                    ServerName = hostName.Trim()
                };
            }

            return (hostFactory, $"{hostName.Trim()}:{port}{virtualHost} (TLS={useSsl})");
        }
    }
}
