using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Specs;
using Edu_Infinite.SharedKernel.ValueObjects;
using FluentValidation;
using NUnit.Framework;

namespace Domain.Tests;

public class CourseTests
{
    private static CourseDefinition Create(string name = "Course", string summary = "Summary",
        string description = "Description", decimal price = 10, Guid? category = null) =>
        new(Guid.NewGuid(), name, summary, description, price,
            new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
            category ?? Guid.NewGuid(), "synthetic-instructor", SkillLevel.BEGINNER);

    [Test]
    public void Course_details_keep_sections_in_registration_order_and_show_the_document_in_its_section()
    {
        var course = Create();
        var introduction = new CourseSection(10, "Introduction");
        var exercises = new CourseSection(20, "Exercises");
        var document = new CourseDocumentContent(0, "Exercise notes", new Blob("https://example.invalid/notes.pdf"));

        course.AddSection(introduction).AddSection(exercises);
        exercises.AddContent(document);

        var details = new GetFullCourseInfoSpec(course.Id.ToString()).Evaluate(new[] { Create(), course }).Single();
        Assert.Multiple(() =>
        {
            Assert.That(details.Sections.Select(section => section.Name), Is.EqualTo(new[] { "Introduction", "Exercises" }));
            Assert.That(introduction.DefinitionId, Is.EqualTo(course.Id));
            Assert.That(exercises.DefinitionId, Is.EqualTo(course.Id));
            Assert.That(introduction.Contents, Is.Empty);
            Assert.That(exercises.Contents.Select(content => content.Title), Is.EqualTo(new[] { "Exercise notes" }));
            Assert.That(document.SectionId, Is.EqualTo(exercises.Id));
        });
    }

    [Test]
    public void Course_details_order_existing_sections_by_their_persisted_ids()
    {
        var course = Create();
        course.AddSection(new CourseSection(20, "Exercises"));
        course.AddSection(new CourseSection(10, "Introduction"));

        var details = new GetFullCourseInfoSpec(course.Id.ToString()).Evaluate(new[] { course }).Single();

        Assert.That(details.Sections.Select(section => section.Id), Is.EqualTo(new[] { 10, 20 }));
    }

    [Test]
    public void Section_name_validation_uses_the_current_section_only()
    {
        var course = Create();
        course.AddSection(new CourseSection("Introduction"));
        course.AddSection(new CourseSection("Exercises"));

        Assert.Throws<ValidationException>(() => course.AddSection(new CourseSection("Introduction")));
        Assert.That(course.Sections.Select(section => section.Name), Is.EqualTo(new[] { "Introduction", "Exercises" }));
    }
    [TestCase(0)]
    [TestCase(10)]
    public void Free_and_paid_courses_are_accepted(int price)
    {
        Assert.That(Create(price: price).FullPrice, Is.EqualTo(price));
    }

    [TestCase("")]
    [TestCase(" ")]
    public void Empty_course_names_are_rejected(string name)
    {
        var error = Assert.Throws<ValidationException>(() => Create(name: name));
        Assert.That(error!.Errors.Select(x => x.PropertyName), Does.Contain("Name"));
    }

    [TestCase(200, true)]
    [TestCase(201, false)]
    public void Course_name_length_boundary_is_enforced(int length, bool accepted)
    {
        if (accepted) Assert.DoesNotThrow(() => Create(name: new string('a', length)));
        else Assert.Throws<ValidationException>(() => Create(name: new string('a', length)));
    }

    [TestCase(500, true)]
    [TestCase(501, false)]
    public void Summary_length_boundary_is_enforced(int length, bool accepted)
    {
        if (accepted) Assert.DoesNotThrow(() => Create(summary: new string('a', length)));
        else Assert.Throws<ValidationException>(() => Create(summary: new string('a', length)));
    }

    [Test]
    public void Negative_course_price_is_rejected()
    {
        var error = Assert.Throws<ValidationException>(() => Create(price: -1));
        Assert.That(error!.Errors.Select(x => x.PropertyName), Does.Contain("FullPrice"));
    }

    [Test]
    public void Missing_description_is_rejected()
    {
        var error = Assert.Throws<ValidationException>(() => Create(description: ""));
        Assert.That(error!.Errors.Select(x => x.PropertyName), Does.Contain("Description"));
    }

    [Test]
    public void Catalog_filters_category_and_active_status_before_pagination()
    {
        var category = Guid.NewGuid();
        var other = Create();
        var inactive = Create(category: category);
        inactive.IsActive = false;
        var first = Create(category: category);
        var second = Create(category: category);
        var result = new CourseListFilterSpec(2, 1, category.ToString())
            .Evaluate(new[] { other, inactive, first, second });
        Assert.That(result, Is.EqualTo(new[] { second }));
    }

    [Test]
    public void Catalog_without_category_includes_active_courses_from_all_categories()
    {
        var courses = new[] { Create(), Create() };
        Assert.That(new CourseListFilterSpec(1, 10).Evaluate(courses), Is.EqualTo(courses));
    }
}
