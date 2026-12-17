
using System.ComponentModel.DataAnnotations;

namespace Employee.API.DTOs;

public class EmployeeRequestDto
{
    [Required]
    [MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(150)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(15)]
    public string? PhoneNumber { get; set; }

    [Range(0, 999999999)]
    public decimal Salary { get; set; }

    public int DepartmentId { get; set; }

    public bool IsActive { get; set; } = true;
}
