using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.SharedKernel.ValueObjects;
using FluentValidation;
using NUnit.Framework;

namespace Domain.Tests;

public class CourseDraftModelTests
{
    [Test]
    public void Publish_requires_valid_content_and_preserves_the_active_flag()
    {
        var details = new CourseDraftDetails("Draft", "Summary", "Description", 0,
            new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
            Guid.NewGuid(), SkillLevel.BEGINNER);
        var draft = CourseDefinition.CreateDraft(details, "synthetic-instructor");
        draft.IsActive = false;
        var section = new CourseSection("Practice");
        draft.AddSection(section);

        Assert.Throws<ValidationException>(() => draft.Publish());
        section.AddContent(new CourseDocumentContent(0, "", new Blob("https://example.invalid/notes.pdf")));
        Assert.Throws<ValidationException>(() => draft.Publish());
        Assert.That(draft.IsDraft, Is.True);

        section.AddAssignment(new CourseAssignment("Task", "Explain your reasoning."));
        draft.Publish();
        Assert.That(draft.IsDraft, Is.False);
        Assert.That(draft.IsActive, Is.False);
    }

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
