using System.ComponentModel.DataAnnotations;

namespace Project.API.Models
{
    public class ProjectModel
    {
        [Key]
        public int ProjectId { get; set; }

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
