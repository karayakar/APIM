using Ayla.Gateway.Data;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi.Models;

using System.IO;

var b = WebApplication.CreateBuilder(args);
//b.Services.AddDbContext<GatewayDbContext>(o =>
//    o.UseNpgsql(b.Configuration.GetConnectionString("pgsql")));

var dataDir = Path.Combine(b.Environment.ContentRootPath, "data");
Directory.CreateDirectory(dataDir); // yoksa oluştur
var sqlitePath = Path.Combine(dataDir, "ayla_apim.db");
var sqliteCstr = $"Data Source={sqlitePath}";

b.Services.AddDbContext<GatewayDbContext>(o =>
   o.UseSqlite(b.Configuration.GetConnectionString(sqliteCstr)));

b.Services.AddEndpointsApiExplorer();
b.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Ayla Admin API",
        Version = "v1",
        Description = "CRUD for routes/upstreams/tenants/plans"
    });
});

var app = b.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();
    db.Database.Migrate();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "AdminApi v1");
        c.RoutePrefix = "swagger";
    });
}


// Example routes endpoint with OpenAPI metadata
app.MapGet("/routes", async (GatewayDbContext db) => await db.ApiRoutes.Include(r => r.Upstream).ToListAsync())
.WithName("ListRoutes").WithOpenApi();


app.MapPost("/routes", async ([FromBody] ApiRoute route, GatewayDbContext db) =>
{
    db.ApiRoutes.Add(route);
    await db.SaveChangesAsync();
    return Results.Created($"/routes/{route.Id}", route);
}).WithName("CreateRoute").WithOpenApi();


app.Run();
