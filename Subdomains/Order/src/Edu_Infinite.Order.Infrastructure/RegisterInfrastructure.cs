using Edu_Infinite.Order.Core.Aggregates.Order;
using Edu_Infinite.Order.Core.Interfaces;
using Edu_Infinite.Order.Infrastructure.Database;
using Edu_Infinite.Order.Infrastructure.Database.Repositories;
using Edu_Infinite.SharedKernel;
using Edu_Infinite.SharedKernel.Interfaces;
using Edu_Infinite.SharedKernel.Utils;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Parbad.Builder;
using Parbad.Gateway.ParbadVirtual;
using Parbad.Storage.EntityFrameworkCore.Builder;
using System.Reflection;

namespace Edu_Infinite.Order.Infrastructure
{
   public static class RegisterInfrastructure
   {
      public static void RegisterOrderApp(this IServiceCollection services)
      {
         var configuration = services.BuildServiceProvider().GetService<IConfiguration>();
         var dbConectionString = configuration!.GetConnectionString("DefaultConnection");
         services.AddDbContext<OrderAppDbContext>(options =>
         {
            options.UseSqlServer(dbConectionString, x => x.MigrationsHistoryTable("__OrderDbMigrationsHistory"));
         });
         services.AddHttpContextAccessor();
         services.AddMediatR(cfg =>
         {
            cfg.RegisterServicesFromAssembly(typeof(RegisterInfrastructure).Assembly);
            cfg.RegisterServicesFromAssembly(typeof(OrderDefinition).Assembly);
         });
         services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
         services.AddParbad()
                .ConfigureGateways(gateways =>
                {
                   gateways.AddParbadVirtual()
                  .WithOptions(options => options.GatewayPath = "/virtual");
                })
                .ConfigureHttpContext(httpContext => httpContext.UseDefaultAspNetCore())
                .ConfigureStorage(storage => storage.UseEfCore(options =>
                {
                   // An Assembly where your migrations files are in it. In this sample the files are in the same project.
                   var migrationsAssemblyName = typeof(RegisterInfrastructure).Assembly
                                                               .GetName()
                                                               .Name;

                   options.ConfigureDbContext = db => db.UseSqlServer(dbConectionString, sql =>
                   {
                      sql.MigrationsAssembly(migrationsAssemblyName);
                      sql.MigrationsHistoryTable("__ParbadDbMigrationsHistory");
                   });

                   ///////////////////////////////////////////////////
                   // Optional Settings for Table names and schemas //
                   ///////////////////////////////////////////////////

                   //options.DefaultSchema = "Parbad";

                   //options.PaymentTableOptions.Name = "TABLE NAME";
                   //options.PaymentTableOptions.Schema = "SCHEMA NAME";

                   //options.TransactionTableOptions.Name = "TABLE NAME";
                   //options.TransactionTableOptions.Schema = "SCHEMA NAME";
                }));
         //services.BuildServiceProvider()!.MigrateDatabase();
         services.RegisterRepos();
      }
      public static WebApplication UseParbadPayment(this WebApplication app)
      {
         app.MapDefaultControllerRoute();
         app.UseParbadVirtualGateway();
         return app;
      }
      private static void RegisterRepos(this IServiceCollection services)
      {
         var domainAssembly = Assembly.GetAssembly(typeof(OrderDefinition))!;
         foreach (var aggregateType in domainAssembly.GetTypes().GetImplementorsOf<IAggregateRoot>())
         {
            services.AddScoped(typeof(IRepository<>).MakeGenericType(aggregateType), typeof(EfRepository<>).MakeGenericType(aggregateType));
            services.AddScoped(typeof(IQueryRepository<>).MakeGenericType(aggregateType), typeof(EfRepository<>).MakeGenericType(aggregateType));
         }
         services.AddScoped<IOrderRepository, OrderRepository>();
      }

      private static void MigrateDatabase(this IServiceProvider services)
      {
         var dbContext = services.CreateScope().ServiceProvider.GetService<OrderAppDbContext>();
         if ((dbContext!.Database.GetPendingMigrations()).Any())
         {
            dbContext!.Database.Migrate();
         }
      }
   }
}
