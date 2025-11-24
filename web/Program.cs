using HitRefresh.WebLedger.Data;
using HitRefresh.WebLedger.Services;
using HitRefresh.WebLedger.Web.Services;
using Microsoft.EntityFrameworkCore;
using Steeltoe.Extensions.Configuration.Placeholder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using System.Text.Json;
var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddPlaceholderResolver();

var mysql = builder.Configuration["ConnectionStrings:mysql"];
//Console.WriteLine(mysql);
// Add services to the container.
builder.Services.AddScoped<AccessMiddleware>();

builder.Services
    .AddEndpointsApiExplorer()
    .AddSwaggerGen();
builder.Services.AddControllers();
builder.Services.AddHealthChecks()
    .AddMySql(
        connectionString: mysql, 
        name: "MySQL",
        failureStatus: HealthStatus.Unhealthy,
        tags: new[] { "db", "sql" }
    );
builder.Services.AddScoped<IConfigManager, DirectConfigManager>();
builder.Services.AddScoped<ILedgerManager, DirectLedgerManager>();
builder.Services.AddLogging();

builder.Services.AddSingleton<AccessMiddleware>();
builder.Services.AddDbContext<LedgerContext>(
    c => c.UseMySql(
        mysql,
        ServerVersion.AutoDetect(mysql),
        b => b.MigrationsAssembly("WebLedger")));
builder.Services.AddRazorPages();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
    app.UseSwagger();
    app.UseSwaggerUI();

    app.UseMiddleware<ErrorHandlingMiddleware>();

}
else
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
    await using var scope = app.Services.CreateAsyncScope();
    var context = scope.ServiceProvider.GetRequiredService<LedgerContext>();
    await context.Database.MigrateAsync();
}



app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();
app.UseMiddleware<AccessMiddleware>();
app.MapRazorPages();

app.MapControllers();
// --- [新增] 配置健康检查接口 ---
// 1. 简单接口 (返回 "Healthy")
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => true,
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "text/plain";
        await context.Response.WriteAsync(report.Status.ToString());
    }
});

// 2. 详细接口 (返回 JSON)
app.MapHealthChecks("/health/detailed", new HealthCheckOptions
{
    Predicate = _ => true,
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var response = new
        {
            status = report.Status.ToString(),
            results = report.Entries.Select(e => new
            {
                key = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = e.Value.Duration.ToString()
            })
        };
        await context.Response.WriteAsJsonAsync(response);
    }
});
// -----------------------------
app.Run();