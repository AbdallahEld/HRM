using HR.Domain.Data.Entities;
using HR.Domain.Repository;
using HR.Domain.UnitOfWork;
using HR.Infrastructure.Persistance;
using MediatR;
using Microsoft.EntityFrameworkCore.Storage;

namespace HR.Infrastructure.UnitOfWork
{
    public class UnitOfWork : IUnitOfWork
    {
        private IDbContextTransaction? _currentTransaction;

        public IAttendanceRepository _AttendanceRepository { get; }
        public IDepartmentRepository _DepartmentRepository { get; }
        public IEmployeeDeductionsRepository _EmployeeDeductionsRepository { get; }
        public IEmployeeRepository _EmployeeRepository { get; }
        public IEmployeeTrainingsRepository _EmployeeTrainingsRepository { get; }
        public ILeaveRepository _LeaveRepository { get; }
        public ILeaveTypeRepository _LeaveTypeRepository { get; }
        public ILocationRepository _LocationRepository { get; }
        public ILocationShiftsRepositroy _LocationShiftsRepositroy { get; }
        public IPayrollRepository _PayrollRepository { get; }
        public IShiftRepository _ShiftRepository { get; }
        public ITrainingRepository _TrainingRepository { get; }
        public IEmployeeLeaveBalanceRepository _EmployeeLeaveBalanceRepository { get; }

        private readonly HRDbContext _dbContext;
        private readonly IMediator _mediator;
        public UnitOfWork(
            IAttendanceRepository attendanceRepository,
            IDepartmentRepository departmentRepository,
            IEmployeeDeductionsRepository employeeDeductionsRepository,
            IEmployeeRepository employeeRepository,
            IEmployeeTrainingsRepository employeeTrainingsRepository,
            ILeaveRepository leaveRepository,
            ILeaveTypeRepository leaveTypeRepository,
            ILocationRepository locationRepository,
            ILocationShiftsRepositroy locationShiftsRepositroy,
            IPayrollRepository payrollRepository,
            IShiftRepository shiftRepository,
            ITrainingRepository trainingRepository,
            IEmployeeLeaveBalanceRepository employeeLeaveBalanceRepository,
            IMediator mediator,
            HRDbContext dbContext)
        {
            _AttendanceRepository = attendanceRepository;
            _DepartmentRepository = departmentRepository;
            _EmployeeDeductionsRepository = employeeDeductionsRepository;
            _EmployeeRepository = employeeRepository;
            _EmployeeTrainingsRepository = employeeTrainingsRepository;
            _LeaveRepository = leaveRepository;
            _LeaveTypeRepository = leaveTypeRepository;
            _LocationRepository = locationRepository;
            _LocationShiftsRepositroy = locationShiftsRepositroy;
            _PayrollRepository = payrollRepository;
            _ShiftRepository = shiftRepository;
            _TrainingRepository = trainingRepository;
            _EmployeeLeaveBalanceRepository = employeeLeaveBalanceRepository;
            _dbContext = dbContext;
            _mediator = mediator;
        }
        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var entitiesWithEvents = _dbContext.ChangeTracker.Entries<BaseEntity>()
                                                             .Select(e => e.Entity)
                                                             .Where(e => e.DomainEvents != null && e.DomainEvents.Any())
                                                             .ToList();

            var domainEvents = entitiesWithEvents.SelectMany(e => e.DomainEvents)
                                                 .ToList();

            entitiesWithEvents.ForEach(e => e.ClearDomainEvents());

            var result = await _dbContext.SaveChangesAsync(cancellationToken);

            foreach(var domianEvent in domainEvents)
            {
                await _mediator.Publish(domianEvent);
            }

            return result;
        }

        public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            if (_currentTransaction != null)
                return;

            _currentTransaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        }

        public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            if (_currentTransaction == null)
                return;

            await _currentTransaction.CommitAsync(cancellationToken);
            await _currentTransaction.DisposeAsync();
            _currentTransaction = null;
        }

        public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            if (_currentTransaction == null)
                return;

            await _currentTransaction.RollbackAsync(cancellationToken);
            await _currentTransaction.DisposeAsync();
            _currentTransaction = null;
        }
    }
}
