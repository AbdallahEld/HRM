using HR.API.ExceptionHandling;
using HR.API.Extensions;
using HR.API.Helper;
using HR.Application.Extensions;
using HR.Domain.Data.Entities.Identity;
using HR.Infrastructure.Extensions;
using Microsoft.AspNetCore.Identity;
using System.Text.Json.Serialization;
using Serilog;
using Serilog.Events;

namespace HR.API
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.

            builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
            builder.Services.AddProblemDetails();

            builder.Services.AddControllers()
                .ConfigureApiBehaviorOptions(options =>
                {
                    options.SuppressModelStateInvalidFilter = true;
                })
                .AddJsonOptions(options =>
                {
                    options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
                });

            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            builder.Services.AddApplication();
            builder.Services.AddInfrastructure(builder.Configuration);
            builder.Services.AddMicrosoftIdentity();
            builder.Services.AddJWT(builder.Configuration);
            builder.Services.AddCORS();
            builder.Host.UseSerilog((context, configuration) =>
            {
                configuration
                    .MinimumLevel.Information()

                    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                    .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
                    .MinimumLevel.Override("System", LogEventLevel.Warning)

                    .Enrich.FromLogContext()
                    .Enrich.WithProperty("Application", "HRManagementSystem")

                    .WriteTo.Console();
            });


            var app = builder.Build();
            app.UseSerilogRequestLogging();

            using (var scope = app.Services.CreateScope())
            {
                var services = scope.ServiceProvider;

                var roleManager = services.GetRequiredService<RoleManager<Role>>();
                var userManager = services.GetRequiredService<UserManager<User>>();

                await AccountsSeeder.SeedRolesAsync(roleManager);
                await AccountsSeeder.SeedAdminAsync(roleManager, userManager);
                await AccountsSeeder.SeedHRManagerAsync(roleManager, userManager);
            }

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            // Configure the HTTP request pipeline.
            app.UseExceptionHandler();

            app.UseHttpsRedirection();

            app.UseCors("AllowAngular");

            app.UseAuthentication();
            app.UseAuthorization();


            app.MapControllers();

            app.Run();
        }
    }
}
