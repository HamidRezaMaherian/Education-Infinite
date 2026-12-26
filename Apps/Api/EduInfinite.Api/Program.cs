using Edu_Infinite.Api.Controllers.Order;
using Edu_Infinite.Api.Services;
using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using SharpGrip.FluentValidation.AutoValidation.Mvc.Extensions;
using System.Reflection;
using static Edu_Infinite.Course.Infrastructure.RegisterInfrastructure;
using static Edu_Infinite.Order.Infrastructure.RegisterInfrastructure;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddControllersWithViews();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(cfg =>
{
   cfg.EnableAnnotations();
});
builder.Services.AddAuthentication()
    .AddJwtBearer(options =>
    {
       options.Authority = builder.Configuration["Identity:Authority"] ?? "https://localhost:44340";
       options.TokenValidationParameters.ValidateAudience = false;
       options.MapInboundClaims = true;
    });
builder.Services.AddAuthorization(options =>
{
   options.AddPolicy(CourseDraftAccess.Policy, policy =>
      policy.AddAuthenticationSchemes(Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme)
         .RequireAuthenticatedUser().RequireAssertion(context => CourseDraftAccess.Allows(context.User)));
   options.AddPolicy(CheckoutOrdersController.Policy, policy =>
      policy.AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
         .RequireAuthenticatedUser().RequireClaim("client_id", "client_web_host"));
   //options.AddPolicy("ApiScope", policy =>
   //{
   //   policy.RequireAuthenticatedUser();
   //   policy.RequireClaim("scope", "api1");
   //});
});
builder.Services.AddSingleton(typeof(IEntityEventPublisher), typeof(GeneralEntityEventPublisher));
builder.Services.RegisterCourseApp();
builder.Services.RegisterOrderApp();
builder.Services.AddAutoMapper(Assembly.GetAssembly(typeof(Edu_Infinite.Api.Shared.Mappers.CourseMapperProfile)));
builder.Services.AddValidatorsFromAssemblyContaining(typeof(Dummy));
builder.Services.AddFluentValidationAutoValidation();
//builder.Services.AddApiVersioning(o =>
//{
//	//o.AssumeDefaultVersionWhenUnspecified = true;
//	//o.DefaultApiVersion = new ApiVersion(1, 0);
//	//o.ReportApiVersions = true;
//	//o.ApiVersionReader = ApiVersionReader.Combine(
//	//new QueryStringApiVersionReader("api-version"),
//	//new HeaderApiVersionReader("X-Version"),
//	//new MediaTypeApiVersionReader("ver"));

//}).AddMvc().AddApiExplorer(options =>
//{
//	options.GroupNameFormat = "'v'V";
//	options.SubstituteApiVersionInUrl = true;
//});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
   app.UseSwagger();
   app.UseSwaggerUI();
}
app.UseStaticFiles(new StaticFileOptions
{
   ServeUnknownFileTypes = true, // In case MIME type is missing
   OnPrepareResponse = ctx =>
   {
      // Allow caching
      ctx.Context.Response.Headers.Append("Accept-Ranges", "bytes");
   }
});
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseCors(conf => conf.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
app.MapControllers();
app.UseParbadPayment();
app.MapDefaultControllerRoute();
app.Run();

file class Dummy { }
