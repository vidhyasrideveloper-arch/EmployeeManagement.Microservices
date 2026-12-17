
using Employee.API.DTOs;
using Employee.API.Models;

namespace Employee.API.Interfaces
{
    public interface IEmployeeCreatedPublisher
    {
        Task PublishAsync(NotificationMessage message);
    }
}
