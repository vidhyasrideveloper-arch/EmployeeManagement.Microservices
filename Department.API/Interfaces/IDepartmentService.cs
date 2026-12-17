using Department.API.DTOs;

namespace Department.API.Interfaces
{
    public interface IDepartmentService
    {
        Task<List<DepartmentResponseDto>> GetAllAsync();

        Task<DepartmentResponseDto?> GetByIdAsync(int id);

        Task<DepartmentResponseDto> CreateAsync(DepartmentRequestDto request);

        Task<DepartmentResponseDto?> UpdateAsync(int id, DepartmentRequestDto request);

        Task<string> DeleteByAsync(int id);
    }
}