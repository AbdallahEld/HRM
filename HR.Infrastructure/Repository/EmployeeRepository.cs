using HR.Domain.Data.Entities;
using HR.Domain.Repository;
using HR.Infrastructure.Persistance;
using Microsoft.EntityFrameworkCore;

namespace HR.Infrastructure.Repository
{
    public class EmployeeRepository : GenericRepository<Employee>, IEmployeeRepository
    {
        private readonly HRDbContext _context;
        public EmployeeRepository(HRDbContext dbContext) : base(dbContext)
        {
            _context = dbContext;
        }
        public async Task AssignManagerToDepartmentEmployeesAsync(int departmentId, int newManagerId, CancellationToken cancellationToken = default)
        {
            await _context.Set<Employee>()
                .Where(e => e.DepartmentId == departmentId && e.Id != newManagerId)
                .ExecuteUpdateAsync(setters => setters
                .SetProperty(e => e.ManagerId, newManagerId), cancellationToken);
        }

        public async Task AssignManagerToSubDepartmentManagerAsync(int parentDepartmentId, int newManagerId, CancellationToken cancellationToken = default)
        {
            var subDeptManagerIds = _context.Set<Department>()
                .Where(d => d.ParentDepartmentId == parentDepartmentId && d.ManagerId.HasValue)
                .Select(d => d.ManagerId!.Value);

            await _context.Set<Employee>()
                .Where(e => subDeptManagerIds.Contains(e.Id) && e.Id != newManagerId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(e => e.ManagerId, newManagerId),
                    cancellationToken);
        }
    }
}
