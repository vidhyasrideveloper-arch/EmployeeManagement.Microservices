using System.ComponentModel.DataAnnotations;

namespace Department.API.DTOs
{
    public class DepartmentRequestDto
    {
        [Required(ErrorMessage = "Department name is required")]
        [StringLength(100, MinimumLength = 2)]
        public string DepartmentName { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;
    }
}
