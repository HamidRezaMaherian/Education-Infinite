using Edu_Infinite.Course.Core.Aggregates.Course;
using NUnit.Framework;

namespace Domain.Tests;

public class CourseQuizScoringTests
{
    private static CourseQuiz CreateUniformQuiz(int questionCount, int correctOptionIndex = 0)
    {
        var questions = Enumerable.Range(1, questionCount)
            .Select(index => new CourseQuizQuestion(
                $"Question {index}?",
                new[] { "Option A", "Option B", "Option C" },
                correctOptionIndex))
            .ToArray();

        return new CourseQuiz("Deterministic Scoring Quiz", questions);
    }

    [Test]
    public void UT01_All_correct_answers_produce_full_score()
    {
        var quiz = CreateUniformQuiz(10, correctOptionIndex: 1);
        var answers = Enumerable.Repeat(1, 10).ToArray();

        var result = quiz.Score(answers);

        Assert.Multiple(() =>
        {
            Assert.That(result.TotalQuestionCount, Is.EqualTo(10));
            Assert.That(result.CorrectAnswerCount, Is.EqualTo(10));
            Assert.That(result.Score, Is.EqualTo(100.00m));
        });
    }

    [Test]
    public void UT02_All_incorrect_answers_produce_zero_score()
    {
        var quiz = CreateUniformQuiz(5, correctOptionIndex: 0);
        var answers = new[] { 1, 2, 1, 2, 1 };

        var result = quiz.Score(answers);

        Assert.Multiple(() =>
        {
            Assert.That(result.TotalQuestionCount, Is.EqualTo(5));
            Assert.That(result.CorrectAnswerCount, Is.EqualTo(0));
            Assert.That(result.Score, Is.EqualTo(0.00m));
        });
    }

    [Test]
    public void UT03_Mixed_answers_calculate_accurate_count_and_percentage()
    {
        var quiz = CreateUniformQuiz(10, correctOptionIndex: 2);
        var answers = new[] { 2, 2, 2, 2, 2, 2, 2, 0, 1, 0 };

        var result = quiz.Score(answers);

        Assert.Multiple(() =>
        {
            Assert.That(result.TotalQuestionCount, Is.EqualTo(10));
            Assert.That(result.CorrectAnswerCount, Is.EqualTo(7));
            Assert.That(result.Score, Is.EqualTo(70.00m));
        });
    }

    [TestCase(3, 2, "66.67")]
    [TestCase(3, 1, "33.33")]
    [TestCase(32, 1, "3.13")]
    [TestCase(32, 5, "15.63")]
    public void UT04_Fractional_scores_round_to_two_decimals_away_from_zero(
        int totalQuestions,
        int correctAnswers,
        string expectedScore)
    {
        var quiz = CreateUniformQuiz(totalQuestions, correctOptionIndex: 0);
        var answers = Enumerable.Repeat(0, correctAnswers)
            .Concat(Enumerable.Repeat(1, totalQuestions - correctAnswers))
            .ToArray();

        var result = quiz.Score(answers);

        Assert.Multiple(() =>
        {
            Assert.That(result.TotalQuestionCount, Is.EqualTo(totalQuestions));
            Assert.That(result.CorrectAnswerCount, Is.EqualTo(correctAnswers));
            Assert.That(result.Score, Is.EqualTo(decimal.Parse(expectedScore, System.Globalization.CultureInfo.InvariantCulture)));
        });
    }

    [Test]
    public void UT05_Too_few_submitted_answers_are_rejected()
    {
        var quiz = CreateUniformQuiz(3);

        Assert.Throws<ArgumentException>(() => quiz.Score(new[] { 0, 0 }));
    }

    [Test]
    public void UT06_Too_many_submitted_answers_are_rejected()
    {
        var quiz = CreateUniformQuiz(3);

        Assert.Throws<ArgumentException>(() => quiz.Score(new[] { 0, 0, 0, 0 }));
    }

    [TestCase(-1)]
    [TestCase(int.MinValue)]
    public void UT07_Invalid_lower_bound_option_index_is_rejected(int invalidOptionIndex)
    {
        var quiz = CreateUniformQuiz(2);

        Assert.Throws<ArgumentOutOfRangeException>(() => quiz.Score(new[] { 0, invalidOptionIndex }));
    }

    [TestCase(3)]
    [TestCase(99)]
    public void UT08_Invalid_upper_bound_option_index_is_rejected(int invalidOptionIndex)
    {
        var quiz = CreateUniformQuiz(2);

        Assert.Throws<ArgumentOutOfRangeException>(() => quiz.Score(new[] { invalidOptionIndex, 0 }));
    }

    [Test]
    public void UT09_Null_or_empty_submissions_are_explicitly_rejected()
    {
        var quiz = CreateUniformQuiz(2);

        Assert.Throws<ArgumentNullException>(() => quiz.Score(null!));
        Assert.Throws<ArgumentException>(() => quiz.Score(Array.Empty<int>()));
    }

    [Test]
    public void UT10_Repeated_identical_submissions_produce_identical_results()
    {
        var quiz = CreateUniformQuiz(3, correctOptionIndex: 1);
        var answers = new[] { 1, 0, 1 };

        var first = quiz.Score(answers);
        var second = quiz.Score(answers);

        Assert.Multiple(() =>
        {
            Assert.That(second, Is.EqualTo(first));
            Assert.That(second.TotalQuestionCount, Is.EqualTo(3));
            Assert.That(second.CorrectAnswerCount, Is.EqualTo(2));
            Assert.That(second.Score, Is.EqualTo(66.67m));
        });
    }

    [Test]
    public void UT11_Scoring_does_not_mutate_quiz_definition_or_submitted_answers()
    {
        var quiz = new CourseQuiz("Immutability Quiz", new[]
        {
            new CourseQuizQuestion("First?", new[] { "A", "B" }, 1),
            new CourseQuizQuestion("Second?", new[] { "X", "Y", "Z" }, 2)
        });
        var answers = new List<int> { 1, 0 };

        var result = quiz.Score(answers);

        Assert.Multiple(() =>
        {
            Assert.That(result.CorrectAnswerCount, Is.EqualTo(1));
            Assert.That(result.Score, Is.EqualTo(50.00m));
            Assert.That(answers, Is.EqualTo(new[] { 1, 0 }));
            Assert.That(quiz.Title, Is.EqualTo("Immutability Quiz"));
            Assert.That(quiz.Questions.Count, Is.EqualTo(2));
            Assert.That(quiz.Questions[0].Prompt, Is.EqualTo("First?"));
            Assert.That(quiz.Questions[0].Options, Is.EqualTo(new[] { "A", "B" }));
            Assert.That(quiz.Questions[0].CorrectOptionIndex, Is.EqualTo(1));
            Assert.That(quiz.Questions[1].Prompt, Is.EqualTo("Second?"));
            Assert.That(quiz.Questions[1].Options, Is.EqualTo(new[] { "X", "Y", "Z" }));
            Assert.That(quiz.Questions[1].CorrectOptionIndex, Is.EqualTo(2));
        });
    }

    [Test]
    public void UT12_Questions_with_different_option_counts_are_validated_independently()
    {
        var quiz = new CourseQuiz("Variable Options Quiz", new[]
        {
            new CourseQuizQuestion("Two options?", new[] { "No", "Yes" }, 1),
            new CourseQuizQuestion("Four options?", new[] { "A", "B", "C", "D" }, 3),
            new CourseQuizQuestion("Three options?", new[] { "Low", "Medium", "High" }, 2)
        });

        var validResult = quiz.Score(new[] { 1, 3, 2 });

        Assert.Multiple(() =>
        {
            Assert.That(validResult.TotalQuestionCount, Is.EqualTo(3));
            Assert.That(validResult.CorrectAnswerCount, Is.EqualTo(3));
            Assert.That(validResult.Score, Is.EqualTo(100.00m));
            Assert.Throws<ArgumentOutOfRangeException>(() => quiz.Score(new[] { 2, 0, 0 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => quiz.Score(new[] { 0, 3, 3 }));
        });
    }

    [Test]
    public void UT13_Invalid_or_empty_quiz_definitions_are_prevented_by_domain_invariants()
    {
        var validQuestion = new CourseQuizQuestion("Valid?", new[] { "Yes", "No" }, 0);

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => new CourseQuiz("Null questions", null!));
            Assert.Throws<ArgumentException>(() => new CourseQuiz("Empty questions", Array.Empty<CourseQuizQuestion>()));
            Assert.Throws<ArgumentException>(() => new CourseQuiz("Null item", new CourseQuizQuestion[] { validQuestion, null! }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CourseQuizQuestion("Bad index", new[] { "Yes", "No" }, 2));
        });
    }

    [Test]
    public void UT14_Scoring_result_does_not_expose_answer_keys_or_correct_option_indexes()
    {
        var quiz = new CourseQuiz("Privacy Quiz", new[]
        {
            new CourseQuizQuestion("Secret question?", new[] { "Wrong", "SecretAnswer" }, 1)
        });

        var result = quiz.Score(new[] { 0 });
        var publicProperties = typeof(CourseQuizScore)
            .GetProperties()
            .Select(property => property.Name)
            .OrderBy(name => name)
            .ToArray();
        var serialized = result.ToString();

        Assert.Multiple(() =>
        {
            Assert.That(publicProperties, Is.EqualTo(new[]
            {
                nameof(CourseQuizScore.CorrectAnswerCount),
                nameof(CourseQuizScore.Score),
                nameof(CourseQuizScore.TotalQuestionCount)
            }));
            Assert.That(serialized, Does.Not.Contain("CorrectOptionIndex"));
            Assert.That(serialized, Does.Not.Contain("SecretAnswer"));
            Assert.That(serialized, Does.Not.Contain("Secret question?"));
        });
    }

    [Test]
    public void UT15_Submitted_answers_are_evaluated_in_authoritative_question_order()
    {
        var quiz = new CourseQuiz("Ordered Quiz", new[]
        {
            new CourseQuizQuestion("First?", new[] { "A", "B", "C" }, 0),
            new CourseQuizQuestion("Second?", new[] { "A", "B", "C" }, 1),
            new CourseQuizQuestion("Third?", new[] { "A", "B", "C" }, 2)
        });

        var orderedCorrect = quiz.Score(new[] { 0, 1, 2 });
        var reversed = quiz.Score(new[] { 2, 1, 0 });

        Assert.Multiple(() =>
        {
            Assert.That(orderedCorrect.CorrectAnswerCount, Is.EqualTo(3));
            Assert.That(orderedCorrect.Score, Is.EqualTo(100.00m));
            Assert.That(reversed.CorrectAnswerCount, Is.EqualTo(1));
            Assert.That(reversed.Score, Is.EqualTo(33.33m));
        });
    }

    [TestCase(10, 0, "0.00")]
    [TestCase(10, 10, "100.00")]
    [TestCase(10, 7, "70.00")]
    [TestCase(3, 2, "66.67")]
    [TestCase(32, 1, "3.13")]
    public void R01_Direct_CourseQuizScore_construction_derives_consistent_score_from_counts(
        int totalQuestionCount,
        int correctAnswerCount,
        string expectedScore)
    {
        var result = new CourseQuizScore(totalQuestionCount, correctAnswerCount);

        Assert.Multiple(() =>
        {
            Assert.That(result.TotalQuestionCount, Is.EqualTo(totalQuestionCount));
            Assert.That(result.CorrectAnswerCount, Is.EqualTo(correctAnswerCount));
            Assert.That(result.Score, Is.EqualTo(decimal.Parse(expectedScore, System.Globalization.CultureInfo.InvariantCulture)));
        });
    }

    [TestCase(0, 0)]
    [TestCase(-1, 0)]
    [TestCase(5, -1)]
    [TestCase(5, 6)]
    public void R01_Direct_CourseQuizScore_construction_rejects_invalid_counts(
        int totalQuestionCount,
        int correctAnswerCount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CourseQuizScore(totalQuestionCount, correctAnswerCount));
    }

    [Test]
    public void R01_UT10_CourseQuizScore_public_contract_prevents_supplying_or_modifying_score()
    {
        var publicConstructors = typeof(CourseQuizScore).GetConstructors();
        var publicProperties = typeof(CourseQuizScore).GetProperties();

        Assert.Multiple(() =>
        {
            Assert.That(publicConstructors, Has.Length.EqualTo(1));
            Assert.That(
                publicConstructors[0].GetParameters().Select(parameter => (parameter.Name, parameter.ParameterType)),
                Is.EqualTo(new[]
                {
                    ("totalQuestionCount", typeof(int)),
                    ("correctAnswerCount", typeof(int))
                }));
            Assert.That(publicProperties.All(property => !property.CanWrite && property.SetMethod is null), Is.True);
        });
    }
}
