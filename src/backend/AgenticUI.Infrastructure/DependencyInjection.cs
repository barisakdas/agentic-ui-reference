using AgenticUI.Application;
using AgenticUI.Application.Approvals;
using AgenticUI.Application.Common;
using AgenticUI.Application.Dashboard;
using AgenticUI.Application.Orders;
using AgenticUI.Application.Products;
using AgenticUI.Infrastructure.Assistant;
using AgenticUI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgenticUI.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAgenticUI(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(provider => new BusinessCalendar(
            provider.GetRequiredService<TimeProvider>(),
            TimeZoneInfo.FindSystemTimeZoneById(configuration["App:TimeZone"] ?? "Europe/Istanbul")));

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(configuration.GetConnectionString("Default") ?? "Data Source=agentic-ui.db"));
        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());

        services.AddScoped<OrderQueries>();
        services.AddScoped<OrderCommands>();
        services.AddScoped<ProductQueries>();
        services.AddScoped<ProductCommands>();
        services.AddScoped<DashboardQueries>();

        services.AddSingleton<PendingCommandStore>();
        services.AddScoped<ICommandHandler, ApplyOrderDiscountHandler>();
        services.AddScoped<CommandProposals>();
        services.AddScoped<CommandApprovals>();
        return services.AddAssistant(configuration);
    }

    /// <summary>Creates and seeds the demo database. With <c>Database:ResetOnStartup</c> it starts fresh every time.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        if (bool.Parse(configuration["Database:ResetOnStartup"] ?? "true"))
            await db.Database.EnsureDeletedAsync();
        if (await db.Database.EnsureCreatedAsync())
            await DemoDataSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<BusinessCalendar>());
    }
}
