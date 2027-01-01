using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.SharedKernel.ValueObjects;
using NUnit.Framework;

namespace Domain.Tests;

public class LearnerCourseProgressTests
{
    [Test]
    public void Completion_counts_once_and_other_learners_have_their_own_progress()
    {
        var course = Course();
        var progress = new LearnerCourseProgress("synthetic-learner", course.Id);
        var other = new LearnerCourseProgress("Synthetic-learner", course.Id);

        Assert.That(progress.CompleteLesson(course, 1), Is.True);
        Assert.That(progress.CompleteLesson(course, 1), Is.False);
        Assert.That(progress.LearnerId, Is.EqualTo("synthetic-learner"));
        Assert.That(progress.CourseId, Is.EqualTo(course.Id));
        Assert.That(progress.GetProgress(course), Is.EqualTo(new CourseProgressSummary(1, 2)));
        Assert.That(progress.GetProgress(course).Percentage, Is.EqualTo(50m));
        Assert.That(other.GetProgress(course).Percentage, Is.Zero);

        Assert.That(progress.CompleteLesson(course, 2), Is.True);
        Assert.That(progress.GetProgress(course).Percentage, Is.EqualTo(100m));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(99)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    public void Invalid_or_ineligible_lesson_ids_are_rejected_without_changing_progress(int lessonId)
    {
        var course = Course();
        var progress = new LearnerCourseProgress("synthetic-learner", course.Id);
        progress.CompleteLesson(course, 1);

        Assert.Throws<ArgumentException>(() => progress.CompleteLesson(course, lessonId));
        Assert.That(progress.GetProgress(course), Is.EqualTo(new CourseProgressSummary(1, 2)));
    }

    [Test]
    public void Only_current_active_lessons_in_active_sections_contribute_to_the_percentage()
    {
        var course = Course();
        var progress = new LearnerCourseProgress("synthetic-learner", course.Id);
        progress.CompleteLesson(course, 1);
        var active = course.Sections.Single(section => section.Id == 10);
        active.AddContent(Document(7));

        Assert.That(progress.GetProgress(course), Is.EqualTo(new CourseProgressSummary(1, 3)));
        Assert.That(progress.GetProgress(course).Percentage, Is.EqualTo(100m / 3));

        active.Contents.Single(content => content.Id == 1).IsActive = false;
        Assert.That(progress.GetProgress(course), Is.EqualTo(new CourseProgressSummary(0, 2)));
    }

    [Test]
    public void A_course_without_eligible_lessons_has_no_defined_percentage()
    {
        var course = Course();
        foreach (var section in course.Sections)
            section.IsActive = false;
        var progress = new LearnerCourseProgress("synthetic-learner", course.Id);

        Assert.That(progress.GetProgress(course), Is.EqualTo(new CourseProgressSummary(0, 0)));
        Assert.That(progress.GetProgress(course).Percentage, Is.Null);
    }

    [Test]
    public void A_different_course_including_the_same_lesson_id_is_rejected()
    {
        var course = Course();
        var other = Course();
        var progress = new LearnerCourseProgress("synthetic-learner", course.Id);

        Assert.Throws<ArgumentException>(() => progress.CompleteLesson(other, 1));
        Assert.Throws<ArgumentException>(() => progress.GetProgress(other));
        Assert.That(progress.GetProgress(course).CompletedLessons, Is.Zero);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Draft_or_inactive_courses_are_ineligible(bool draft)
    {
        var course = Course(draft);
        course.IsActive = draft;
        var progress = new LearnerCourseProgress("synthetic-learner", course.Id);

        Assert.Throws<InvalidOperationException>(() => progress.CompleteLesson(course, 1));
        Assert.Throws<InvalidOperationException>(() => progress.GetProgress(course));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("learner ")]
    public void Invalid_learner_subjects_are_rejected(string? learnerId)
    {
        Assert.Throws<ArgumentException>(() => new LearnerCourseProgress(learnerId!, Guid.NewGuid()));
    }

    [Test]
    public void The_subject_length_and_course_identifier_follow_the_access_contract()
    {
        var courseId = Guid.NewGuid();
        Assert.That(new LearnerCourseProgress(new string('x', 450), courseId).LearnerId.Length, Is.EqualTo(450));
        Assert.Throws<ArgumentException>(() => new LearnerCourseProgress(new string('x', 451), courseId));
        Assert.Throws<ArgumentException>(() => new LearnerCourseProgress("synthetic-learner", Guid.Empty));
    }

    [Test]
    public void Rehydrated_completion_ids_are_distinct_and_copied_and_must_be_positive()
    {
        var course = Course();
        var ids = new[] { 1, 1, 3 };
        var progress = new LearnerCourseProgress("synthetic-learner", course.Id, ids);
        ids[0] = 2;
        Assert.That(progress.GetProgress(course), Is.EqualTo(new CourseProgressSummary(1, 2)));
        Assert.That(progress.CompleteLesson(course, 1), Is.False);
        Assert.Throws<ArgumentException>(() => new LearnerCourseProgress("synthetic-learner", course.Id, new[] { 0 }));
    }

    private static CourseDefinition Course(bool draft = false)
    {
        var details = new CourseDraftDetails("Course", "Summary", "Description", 0,
            new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
            Guid.NewGuid(), SkillLevel.BEGINNER);
        var course = draft ? CourseDefinition.CreateDraft(details, "synthetic-instructor")
            : new CourseDefinition(Guid.NewGuid(), details.Name, details.ShortDescription, details.Description,
                details.FullPrice, details.MainImage, details.IntroVideo, details.CategoryId, "synthetic-instructor", details.Level);
        var section = new CourseSection(10, "Lessons");
        section.AddContent(Document(1));
        section.AddContent(new CourseVideoContent(0, "Video", new Blob("https://example.invalid/video.mp4"), 1) { Id = 2 });
        section.AddContent(Document(3, active: false));
        section.AddContent(Document(0));
        section.AddQuiz(new CourseQuiz("Quiz", new[] { new CourseQuizQuestion("Question", new[] { "Yes", "No" }, 0) }) { Id = 5 });
        section.AddAssignment(new CourseAssignment("Assignment", "Instructions") { Id = 6 });
        var inactive = new CourseSection(20, "Inactive") { IsActive = false };
        inactive.AddContent(Document(4));
        course.AddSection(section);
        course.AddSection(inactive);
        return course;
    }

    private static CourseDocumentContent Document(int id, bool active = true) =>
        new(0, "Document", new Blob("https://example.invalid/lesson.pdf")) { Id = id, IsActive = active };
}
