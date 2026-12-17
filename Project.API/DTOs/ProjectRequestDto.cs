using System.ComponentModel.DataAnnotations;

namespace Project.API.DTOs
{
    public class ProjectRequestDto
    {
        [Required]
        [MaxLength(100)]
        public string ProjectName { get; set; } = string.Empty;

        public string? Description { get; set; }

        public DateTime StartDate { get; set; }

        public DateTime? EndDate { get; set; }

        [MaxLength(30)]
        public string Status { get; set; } = "Pending";
    }
}