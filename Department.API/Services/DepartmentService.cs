using Department.API.DTOs;
using Department.API.Interfaces;
using Department.API.Models;

namespace Department.API.Services
{
    public class DepartmentService : IDepartmentService
    {
        private readonly IDepartmentRepository _departmentRepository;

        public DepartmentService(IDepartmentRepository departmentRepository)
        {
            _departmentRepository = departmentRepository;
        }

        // CREATE
        public async Task<DepartmentResponseDto> CreateAsync(DepartmentRequestDto request)
        {
            var departmentEntity = new DepartmentEntity
            {
                DepartmentName = request.DepartmentName,
                IsActive = request.IsActive
            };

            var department = await _departmentRepository.CreateAsync(departmentEntity);

            return MapToResponse(department);
        }

        // UPDATE
        public async Task<DepartmentResponseDto?> UpdateAsync(int id, DepartmentRequestDto request)
        {
            var departmentEntity = new DepartmentEntity
            {
                DepartmentId = id,
                DepartmentName = request.DepartmentName,
                IsActive = request.IsActive
            };

            var department = await _departmentRepository.UpdateAsync(departmentEntity);

            if (department == null)
            {
                return null;
            }

            return MapToResponse(department);
        }

        // GET ALL
        public async Task<List<DepartmentResponseDto>> GetAllAsync()
        {
            var departments = await _departmentRepository.GetAllAsync();

            return departments.Select(MapToResponse).ToList();
        }

        // GET BY ID
        public async Task<DepartmentResponseDto?> GetByIdAsync(int id)
        {
            var department = await _departmentRepository.GetByIdAsync(id);

            if (department == null)
            {
                return null;
            }

            return MapToResponse(department);
        }

        // DELETE
        public async Task<string> DeleteByAsync(int id)
        {
            return await _departmentRepository.DeleteByAsync(id);
        }

        // ENTITY TO RESPONSE DTO
        private static DepartmentResponseDto MapToResponse(DepartmentEntity department)
        {
            return new DepartmentResponseDto
            {
                DepartmentId = department.DepartmentId,
                DepartmentName = department.DepartmentName,
                IsActive = department.IsActive
            };
        }
    }
}