using AutoMapper;
using Edu_Infinite.Identity.API.Mapper;
using Edu_Infinite.Identity.API.Models;
using Edu_Infinite.Identity.Shared.Dtos;
using Edu_Infinite.SharedKernel.ValueObjects;
using NUnit.Framework;

namespace Identity.UnitTests;

public class InstructorMappingTests
{
    private const string AvatarUrl = "https://example.invalid/avatar.png";
    private static readonly IMapper Mapper =
        new MapperConfiguration(config => config.AddProfile<DefaultMapper>()).CreateMapper();

    [Test]
    public void Instructor_maps_profile_and_contact_fields_to_dto()
    {
        var instructor = new Instructor
        {
            FirstName = "Example",
            LastName = "Instructor",
            AboutMe = "Teaches introductory courses.",
            UserName = "example-instructor",
            Email = "instructor@example.invalid",
            PhoneNumber = "+12025550101",
            Avatar = new Blob(AvatarUrl)
        };

        var dto = Mapper.Map<InstructorDto>(instructor);

        Assert.Multiple(() =>
        {
            Assert.That(dto.FirstName, Is.EqualTo(instructor.FirstName));
            Assert.That(dto.LastName, Is.EqualTo(instructor.LastName));
            Assert.That(dto.AboutMe, Is.EqualTo(instructor.AboutMe));
            Assert.That(dto.UserName, Is.EqualTo(instructor.UserName));
            Assert.That(dto.Email, Is.EqualTo(instructor.Email));
            Assert.That(dto.PhoneNumber, Is.EqualTo(instructor.PhoneNumber));
            Assert.That(dto.Avatar, Is.EqualTo(AvatarUrl));
        });
    }

    [Test]
    public void Dto_updates_instructor_profile_fields()
    {
        var dto = new InstructorDto
        {
            FirstName = "Example",
            LastName = "Instructor",
            AboutMe = "Updated introduction.",
            UserName = "example-instructor",
            Email = "instructor@example.invalid",
            PhoneNumber = "+12025550101",
            Avatar = AvatarUrl
        };
        var instructor = new Instructor { Id = "synthetic-id", AboutMe = "Previous introduction." };

        Mapper.Map(dto, instructor);

        Assert.Multiple(() =>
        {
            Assert.That(instructor.Id, Is.EqualTo("synthetic-id"));
            Assert.That(instructor.FirstName, Is.EqualTo(dto.FirstName));
            Assert.That(instructor.LastName, Is.EqualTo(dto.LastName));
            Assert.That(instructor.AboutMe, Is.EqualTo(dto.AboutMe));
            Assert.That(instructor.UserName, Is.EqualTo(dto.UserName));
            Assert.That(instructor.Email, Is.EqualTo(dto.Email));
            Assert.That(instructor.PhoneNumber, Is.EqualTo(dto.PhoneNumber));
            Assert.That(instructor.Avatar.ToString(), Is.EqualTo(AvatarUrl));
        });
    }
}
