using Employee.API.DTOs;
using Employee.API.Interfaces;
using Employee.API.Models;

namespace Employee.API.Services
{
    public class EmployeeService : IEmployeeService
    {
        private readonly IEmployeeRepository _employeeRepository;
        private readonly IEmployeeCreatedPublisher _publisher;
        public EmployeeService(IEmployeeRepository employeeRepository, IEmployeeCreatedPublisher publisher)
        {
            _employeeRepository = employeeRepository;
            _publisher = publisher;
        }


        public async Task<EmployeeResponseDto> CreateAsync(EmployeeRequestDto dto)
        {
            var employee = new EmployeeEntity
            {
                FullName = dto.FullName,
                Email = dto.Email,
                PhoneNumber = dto.PhoneNumber,
                DepartmentId = dto.DepartmentId,
                Salary = dto.Salary,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.Now
            };

            // Step 1: Save employee into SQL Server
            var result = await _employeeRepository.CreateAsync(employee);

            // Step 2: Prepare notification message
            var notification = new NotificationMessage
            {
                EmployeeId = result.EmployeeId,
                EmployeeName = result.FullName,
                Email = result.Email,
                Subject = "Employee Created Successfully",
                Message = $"Hello {result.FullName}, your employee registration was successful."
            };

            // Step 3: Publish notification to RabbitMQ
            await _publisher.PublishAsync(notification);

            // Step 4: Return employee response
            return new EmployeeResponseDto
            {
                EmployeeId = result.EmployeeId,
                FullName = result.FullName,
                Email = result.Email,
                PhoneNumber = result.PhoneNumber,
                Salary = result.Salary,
                DepartmentId = result.DepartmentId,
                IsActive = result.IsActive,
                CreatedAt = result.CreatedAt
            };
        }


        public async Task<EmployeeResponseDto> UpdateAsync(
           int id, EmployeeRequestDto dto)
        {
            var employee = await _employeeRepository.GetByIdAsync(id);

            if(employee==null)
            throw new KeyNotFoundException ("Employee Not Found");

            employee.FullName = dto.FullName;
            employee.Email = dto.Email;
            employee.PhoneNumber = dto.PhoneNumber;
            employee.Salary = dto.Salary;
            employee.DepartmentId = dto.DepartmentId;
            employee.IsActive = dto.IsActive;


            var updatedEmployee = await _employeeRepository.UpdateAsync(employee);

            return new EmployeeResponseDto
            {
                EmployeeId = updatedEmployee.EmployeeId,
                FullName = updatedEmployee.FullName,
                Email = updatedEmployee.Email,
                PhoneNumber = updatedEmployee.PhoneNumber,
                Salary = updatedEmployee.Salary,
                DepartmentId = updatedEmployee.DepartmentId,
                IsActive = updatedEmployee.IsActive,
                CreatedAt = updatedEmployee.CreatedAt

            };
        }

        public async Task<List<EmployeeResponseDto>> GetAllAsync()
        {
            var employees = await _employeeRepository.GetAllAsync();


            return employees.Select(e=> new EmployeeResponseDto
            {
                EmployeeId=e.EmployeeId,
                FullName=e.FullName,
                Email=e.Email,
                PhoneNumber=e.PhoneNumber,
                Salary=e.Salary,
                DepartmentId=e.DepartmentId,
                IsActive=e.IsActive,
                CreatedAt=e.CreatedAt,

            }).ToList();
        }


        public async Task<EmployeeResponseDto?> GetByIdAsync(int id)
        {
            var employee = await _employeeRepository.GetByIdAsync(id);
            if (employee == null)
                return null;

            return new EmployeeResponseDto
            {
                EmployeeId = employee.EmployeeId,
                FullName = employee.FullName,
                Email = employee.Email,
                PhoneNumber = employee.PhoneNumber,
                Salary = employee.Salary,
                DepartmentId = employee.DepartmentId,
                IsActive = employee.IsActive,
                CreatedAt = employee.CreatedAt
            };


        }

        public async Task<string> DeleteAsync(int id)
        {
            return await _employeeRepository.DeleteAsync(id);
        }

    }
}
