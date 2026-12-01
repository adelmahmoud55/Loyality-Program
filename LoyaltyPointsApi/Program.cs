using System.Text.Json.Serialization;
using LoyaltyPointsApi.Storage;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace LoyaltyPointsApi
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // By default ASP.NET Core accepts quoted numbers like "25" for int fields.
            // Keep number parsing strict so points must be an actual JSON integer.
            builder.Services
                .AddControllers()
                .AddJsonOptions(options =>
                {
                    options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict;
                });

            builder.Services.AddSingleton<LoyaltyStore>();

            var app = builder.Build();

            app.MapControllers();

            app.Run();
        }
    }
}
