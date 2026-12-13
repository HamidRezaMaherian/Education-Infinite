using Edu_Infinite.Course.Core.Aggregates.Course;
using NUnit.Framework;

namespace Domain.Tests;

public class CourseDefinitionContentTests
{
    [Test]
    public void Section_accepts_a_quiz_and_an_assignment_with_ordered_questions_and_options()
    {
        var section = new CourseSection(12, "Practice");
        var options = new[] { "First", "Second" };
        var first = new CourseQuizQuestion("First question?", options, 1);
        var second = new CourseQuizQuestion("Second question?", new[] { "Yes", "No" }, 0);
        var questions = new[] { first, second };
        var quiz = new CourseQuiz("Check your understanding", questions);
        var assignment = new CourseAssignment("Practice task", "Explain your reasoning.");

        section.AddQuiz(quiz);
        section.AddAssignment(assignment);
        options[1] = "Changed option";
        questions[0] = second;

        Assert.Multiple(() =>
        {
            Assert.That(section.Quizzes.Single().SectionId, Is.EqualTo(12));
            Assert.That(section.Assignments.Single().SectionId, Is.EqualTo(12));
            Assert.That(quiz.Questions.Select(question => question.Prompt),
                Is.EqualTo(new[] { "First question?", "Second question?" }));
            Assert.That(quiz.Questions[0].Options, Is.EqualTo(new[] { "First", "Second" }));
            Assert.That(quiz.Questions[0].CorrectOptionIndex, Is.EqualTo(1));
            Assert.That(assignment.Instructions, Is.EqualTo("Explain your reasoning."));
        });
    }

    [TestCase("", "First", "Second", 0)]
    [TestCase("Prompt", "", "Second", 0)]
    [TestCase("Prompt", "First", " first ", 0)]
    [TestCase("Prompt", "First", "Second", -1)]
    [TestCase("Prompt", "First", "Second", 2)]
    public void Invalid_multiple_choice_questions_are_rejected(string prompt, string first, string second, int correct)
    {
        Assert.Catch<ArgumentException>(() => new CourseQuizQuestion(prompt, new[] { first, second }, correct));
    }

    [Test]
    public void Questions_need_at_least_two_options()
    {
        Assert.Throws<ArgumentException>(() => new CourseQuizQuestion("Prompt", new[] { "Only option" }, 0));
    }

    [Test]
    public void Quiz_definitions_need_a_title_and_at_least_one_question()
    {
        var question = new CourseQuizQuestion("Prompt", new[] { "First", "Second" }, 0);

        Assert.Throws<ArgumentException>(() => new CourseQuiz("", new[] { question }));
        Assert.Throws<ArgumentException>(() => new CourseQuiz("Quiz", Array.Empty<CourseQuizQuestion>()));
    }

    [TestCase("", "Write a paragraph.")]
    [TestCase("Exercise", " ")]
    public void Assignment_definitions_need_a_title_and_instructions(string title, string instructions)
    {
        Assert.Throws<ArgumentException>(() => new CourseAssignment(title, instructions));
    }
}
