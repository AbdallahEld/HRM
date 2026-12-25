using FluentValidation;
using HR.Application.Behaviors;
using HR.Application.Features.Attendance.Services;
using HR.Application.Features.Departments.Services.DepartmentCapacityValidator;
using HR.Application.Features.Departments.Services.DepartmentHierarchyValidator;
using HR.Application.Features.Leave.Services.ValidateLeaveBalance;
using HR.Application.Features.Leave.Services.ValidateNoOverlap;
using HR.Application.Features.Leave.Services.ValidatePastDate;
using HR.Application.Features.Leaves.Services.ValidateActualManager;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace HR.Application.Extensions
{
    public static class ApplicationServices
    {
        public static void AddApplication(this IServiceCollection services)
        {
            var applicationAssembly = typeof(ApplicationServices).Assembly;
            
            services.AddMediatR(cfg =>
            {
                cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly());

                cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));

                cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            });

            services.AddValidatorsFromAssembly(applicationAssembly);

            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
            services.AddScoped<IDepartmentCapacityValidator, DepartmentCapacityValidator>();
            services.AddScoped<IDepartmentHierarchyValidator, DepartmentHierarchyValidator>();
            services.AddScoped<INoOverlapChecker, NoOverlapChecker>();
            services.AddScoped<ILeaveBalanceChecker, LeaveBalanceChecker>();
            services.AddScoped<IPastDateChecker, PastDateChecker>();
            services.AddScoped<IClockService, ClockService>();
            services.AddScoped<IValidateActualManager, ValidateActualManager>();
            services.AddSingleton(TimeProvider.System);
        }
    }
}
