using Edu_Infinite.Course.Core.Aggregates.Course;
using NUnit.Framework;

namespace Domain.Tests;

public class CourseQuizAttemptResultTests
{
    private static readonly DateTime AttemptedAt = new DateTime(2026, 12, 23, 10, 15, 30, DateTimeKind.Utc).AddTicks(1234567);

    private static CourseQuiz CreatePersistedQuiz(int id = 7)
    {
        return new CourseQuiz("Attempt Quiz", new[]
        {
            new CourseQuizQuestion("First?", new[] { "A", "B" }, 0),
            new CourseQuizQuestion("Second?", new[] { "A", "B" }, 1),
            new CourseQuizQuestion("Third?", new[] { "A", "B", "SecretAnswer" }, 2)
        })
        { Id = id };
    }

    [Test]
    public void AR01_Record_uses_authoritative_quiz_scoring_and_keeps_identity()
    {
        var quiz = CreatePersistedQuiz();
        var attemptId = Guid.NewGuid();
        var answers = new[] { 0, 1, 0 };

        var result = CourseQuizAttemptResult.Record(attemptId, quiz, "learner-sub", answers, AttemptedAt);

        Assert.Multiple(() =>
        {
            Assert.That(result.AttemptId, Is.EqualTo(attemptId));
            Assert.That(result.QuizId, Is.EqualTo(7));
            Assert.That(result.LearnerSubject, Is.EqualTo("learner-sub"));
            Assert.That(result.AttemptedAtUtc, Is.EqualTo(AttemptedAt));
            Assert.That(result.AttemptedAtUtc.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(result.TotalQuestionCount, Is.EqualTo(3));
            Assert.That(result.CorrectAnswerCount, Is.EqualTo(2));
            Assert.That(result.Score, Is.EqualTo(quiz.Score(answers)));
            Assert.That(result.Score.Score, Is.EqualTo(66.67m));
        });
    }

    [Test]
    public void AR02_Invalid_identities_are_rejected()
    {
        var quiz = CreatePersistedQuiz();
        var answers = new[] { 0, 1, 2 };

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentException>(() => CourseQuizAttemptResult.Record(Guid.Empty, quiz, "learner", answers, AttemptedAt));
            Assert.Throws<ArgumentNullException>(() => CourseQuizAttemptResult.Record(Guid.NewGuid(), null!, "learner", answers, AttemptedAt));
            Assert.Throws<ArgumentException>(() => CourseQuizAttemptResult.Record(Guid.NewGuid(), CreatePersistedQuiz(0), "learner", answers, AttemptedAt));
            Assert.Throws<ArgumentException>(() => CourseQuizAttemptResult.Record(Guid.NewGuid(), CreatePersistedQuiz(-3), "learner", answers, AttemptedAt));
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("learner ")]
    public void AR03_Invalid_learner_subject_shapes_are_rejected(string? learnerSubject)
    {
        Assert.Throws(Is.InstanceOf<ArgumentException>(), () =>
            CourseQuizAttemptResult.Record(Guid.NewGuid(), CreatePersistedQuiz(), learnerSubject!, new[] { 0, 1, 2 }, AttemptedAt));
    }

    [Test]
    public void AR04_Learner_subject_length_matches_identity_boundary()
    {
        var quiz = CreatePersistedQuiz();
        var maxLength = new string('s', CourseQuizAttemptResult.LearnerSubjectMaxLength);

        Assert.Multiple(() =>
        {
            Assert.That(CourseQuizAttemptResult.Record(Guid.NewGuid(), quiz, maxLength, new[] { 0, 1, 2 }, AttemptedAt).LearnerSubject,
                Is.EqualTo(maxLength));
            Assert.Throws<ArgumentException>(() =>
                CourseQuizAttemptResult.Record(Guid.NewGuid(), quiz, maxLength + "s", new[] { 0, 1, 2 }, AttemptedAt));
        });
    }

    [Test]
    public void AR05_Non_utc_or_default_timestamps_are_rejected()
    {
        var quiz = CreatePersistedQuiz();
        var answers = new[] { 0, 1, 2 };

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentException>(() => CourseQuizAttemptResult.Record(Guid.NewGuid(), quiz, "learner", answers,
                DateTime.SpecifyKind(AttemptedAt, DateTimeKind.Local)));
            Assert.Throws<ArgumentException>(() => CourseQuizAttemptResult.Record(Guid.NewGuid(), quiz, "learner", answers,
                DateTime.SpecifyKind(AttemptedAt, DateTimeKind.Unspecified)));
            Assert.Throws<ArgumentException>(() => CourseQuizAttemptResult.Record(Guid.NewGuid(), quiz, "learner", answers,
                DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc)));
        });
    }

    [Test]
    public void AR06_Invalid_question_counts_or_answers_are_rejected_by_scoring()
    {
        var quiz = CreatePersistedQuiz();

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => CourseQuizAttemptResult.Record(Guid.NewGuid(), quiz, "learner", null!, AttemptedAt));
            Assert.Throws<ArgumentException>(() => CourseQuizAttemptResult.Record(Guid.NewGuid(), quiz, "learner", new[] { 0, 1 }, AttemptedAt));
            Assert.Throws<ArgumentException>(() => CourseQuizAttemptResult.Record(Guid.NewGuid(), quiz, "learner", new[] { 0, 1, 2, 0 }, AttemptedAt));
            Assert.Throws<ArgumentOutOfRangeException>(() => CourseQuizAttemptResult.Record(Guid.NewGuid(), quiz, "learner", new[] { 0, 1, 3 }, AttemptedAt));
        });
    }

    [Test]
    public void AR07_Public_contract_is_immutable_and_has_no_answer_keys()
    {
        var type = typeof(CourseQuizAttemptResult);
        var properties = type.GetProperties();
        var result = CourseQuizAttemptResult.Record(Guid.NewGuid(), CreatePersistedQuiz(), "learner", new[] { 0, 0, 0 }, AttemptedAt);
        var json = System.Text.Json.JsonSerializer.Serialize(result);

        Assert.Multiple(() =>
        {
            Assert.That(type.GetConstructors(), Is.Empty);
            Assert.That(properties.All(property => property.SetMethod is null || !property.SetMethod.IsPublic), Is.True);
            Assert.That(properties.Select(property => property.Name).OrderBy(name => name), Is.EqualTo(new[]
            {
                nameof(CourseQuizAttemptResult.AttemptedAtUtc),
                nameof(CourseQuizAttemptResult.AttemptId),
                nameof(CourseQuizAttemptResult.CorrectAnswerCount),
                nameof(CourseQuizAttemptResult.LearnerSubject),
                nameof(CourseQuizAttemptResult.QuizId),
                nameof(CourseQuizAttemptResult.Score),
                nameof(CourseQuizAttemptResult.TotalQuestionCount)
            }));
            Assert.That(properties.Any(property => property.PropertyType == typeof(CourseQuiz)
                || property.PropertyType == typeof(CourseQuizQuestion)), Is.False);
            Assert.That(json, Does.Not.Contain("CorrectOptionIndex"));
            Assert.That(json, Does.Not.Contain("SecretAnswer"));
            Assert.That(json, Does.Not.Contain("Third?"));
        });
    }

    [Test]
    public void AR08_Same_outcome_comparison_covers_every_stored_value()
    {
        var quiz = CreatePersistedQuiz();
        var attemptId = Guid.NewGuid();
        var original = CourseQuizAttemptResult.Record(attemptId, quiz, "learner", new[] { 0, 1, 0 }, AttemptedAt);

        Assert.Multiple(() =>
        {
            Assert.That(original.IsSameOutcomeAs(CourseQuizAttemptResult.Record(attemptId, quiz, "learner", new[] { 0, 1, 1 }, AttemptedAt)), Is.True);
            Assert.That(original.IsSameOutcomeAs(CourseQuizAttemptResult.Record(attemptId, quiz, "Learner", new[] { 0, 1, 0 }, AttemptedAt)), Is.False);
            Assert.That(original.IsSameOutcomeAs(CourseQuizAttemptResult.Record(attemptId, quiz, "learner", new[] { 0, 1, 2 }, AttemptedAt)), Is.False);
            Assert.That(original.IsSameOutcomeAs(CourseQuizAttemptResult.Record(attemptId, CreatePersistedQuiz(8), "learner", new[] { 0, 1, 0 }, AttemptedAt)), Is.False);
            Assert.That(original.IsSameOutcomeAs(CourseQuizAttemptResult.Record(attemptId, quiz, "learner", new[] { 0, 1, 0 }, AttemptedAt.AddTicks(1))), Is.False);
            Assert.That(original.IsSameOutcomeAs(CourseQuizAttemptResult.Record(Guid.NewGuid(), quiz, "learner", new[] { 0, 1, 0 }, AttemptedAt)), Is.False);
        });
    }
}
