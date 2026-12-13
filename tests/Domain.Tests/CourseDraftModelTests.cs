using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.SharedKernel.ValueObjects;
using FluentValidation;
using NUnit.Framework;

namespace Domain.Tests;

public class CourseDraftModelTests
{
    [Test]
    public void Invalid_draft_edit_leaves_existing_details_and_section_untouched()
    {
        var details = new CourseDraftDetails("Original", "Summary", "Description", 0,
            new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
            Guid.NewGuid(), SkillLevel.BEGINNER);
        var draft = CourseDefinition.CreateDraft(details, "synthetic-instructor");

        Assert.Throws<ValidationException>(() =>
            draft.EditDraft(details with { Name = "" }, new CourseDraftSectionEdit(null, "Practice")));
        Assert.That(draft.Name, Is.EqualTo("Original"));
        Assert.That(draft.Sections, Is.Empty);
    }
}
