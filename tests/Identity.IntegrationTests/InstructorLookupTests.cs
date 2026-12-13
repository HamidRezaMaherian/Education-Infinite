using AutoMapper;
using Edu_Infinite.Identity.API.API;
using Edu_Infinite.Identity.API.Mapper;
using Edu_Infinite.Identity.API.Models;
using Edu_Infinite.Identity.Shared.Dtos;
using Edu_Infinite.SharedKernel.ValueObjects;
using IdentityServerAspNetIdentity.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Identity.IntegrationTests;

public class InstructorLookupTests
{
    [Test]
    public async Task Existing_username_returns_the_matching_instructor_profile()
    {
        var response = await Lookup("target-instructor");

        Assert.That(response.Value, Is.TypeOf<InstructorDto>());
        var instructor = (InstructorDto)response.Value!;
        Assert.Multiple(() =>
        {
            Assert.That(instructor.UserName, Is.EqualTo("target-instructor"));
            Assert.That(instructor.FirstName, Is.EqualTo("Target"));
            Assert.That(instructor.LastName, Is.EqualTo("Instructor"));
            Assert.That(instructor.AboutMe, Is.EqualTo("Teaches the target course."));
            Assert.That(instructor.Avatar, Is.EqualTo("https://example.invalid/target.png"));
        });
    }

    [Test]
    public async Task Missing_username_returns_an_ok_result_with_no_profile()
    {
        var response = await Lookup("missing-instructor");

        Assert.That(response.Value, Is.Null);
    }

    private static async Task<OkObjectResult> Lookup(string username)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<IdentityAppDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>().AddEntityFrameworkStores<IdentityAppDbContext>();
        await using var provider = services.BuildServiceProvider();

        await using (var seedScope = provider.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<IdentityAppDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.Instructors.AddRange(
                new Instructor
                {
                    UserName = "other-instructor",
                    FirstName = "Other",
                    LastName = "Instructor",
                    AboutMe = "Teaches another course.",
                    Avatar = new Blob("https://example.invalid/other.png")
                },
                new Instructor
                {
                    UserName = "target-instructor",
                    FirstName = "Target",
                    LastName = "Instructor",
                    AboutMe = "Teaches the target course.",
                    Avatar = new Blob("https://example.invalid/target.png")
                });
            await db.SaveChangesAsync();
        }

        await using var queryScope = provider.CreateAsyncScope();
        var users = queryScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var mapper = new MapperConfiguration(config => config.AddProfile<DefaultMapper>()).CreateMapper();
        var controller = new InstructorController(users, mapper);

        var result = await controller.GetByUserName(username);

        Assert.That(result, Is.TypeOf<OkObjectResult>());
        return (OkObjectResult)result;
    }
}
