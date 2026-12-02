using Microsoft.EntityFrameworkCore;
using UavRoutePlanner.Api.Extensions;
using UavRoutePlanner.DAL.DataBase;

internal class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddApplicationServices();

        var app = builder.Build();

        using (var scope = app.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.Migrate();
        }

        app.UseApplicationMiddlewares();

        app.Run();
    }
}