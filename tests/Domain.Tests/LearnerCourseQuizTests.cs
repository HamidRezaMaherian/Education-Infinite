using System.Reflection;
using System.Text.Json;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Interfaces;
using Edu_Infinite.SharedKernel;
using NUnit.Framework;

namespace Domain.Tests;

public class LearnerCourseQuizTests
{
   [Test]
   public void LQ01_Read_model_preserves_quiz_identity_title_and_exact_question_and_option_order()
   {
      var sourceQuestions = new List<LearnerCourseQuizQuestion>
      {
         new("Zeta first?", new[] { "Zulu", "Alpha", "Bravo" }),
         new("Alpha second?", new[] { "10", "02" })
      };

      var quiz = new LearnerCourseQuiz(42, "Module Quiz", sourceQuestions);

      Assert.Multiple(() =>
      {
         Assert.That(quiz.QuizId, Is.EqualTo(42));
         Assert.That(quiz.Title, Is.EqualTo("Module Quiz"));
         Assert.That(quiz.Questions, Has.Count.EqualTo(2));
         Assert.That(quiz.Questions[0].Prompt, Is.EqualTo("Zeta first?"));
         Assert.That(quiz.Questions[0].Options, Is.EqualTo(new[] { "Zulu", "Alpha", "Bravo" }));
         Assert.That(quiz.Questions[1].Prompt, Is.EqualTo("Alpha second?"));
         Assert.That(quiz.Questions[1].Options, Is.EqualTo(new[] { "10", "02" }));
      });
   }

   [Test]
   public void LQ02_Read_model_defensively_copies_inputs_and_exposes_immutable_collections()
   {
      var options = new List<string> { "First option", "Second option", "Third option" };
      var question = new LearnerCourseQuizQuestion("Prompt?", options);
      var questions = new List<LearnerCourseQuizQuestion> { question };
      var quiz = new LearnerCourseQuiz(7, "Immutable Quiz", questions);

      options[0] = "Mutated option";
      options.Add("Fourth option");
      questions.Clear();

      Assert.Multiple(() =>
      {
         Assert.That(quiz.Questions, Has.Count.EqualTo(1));
         Assert.That(quiz.Questions[0].Options, Is.EqualTo(new[] { "First option", "Second option", "Third option" }));
         Assert.Throws<NotSupportedException>(() => ((ICollection<LearnerCourseQuizQuestion>)quiz.Questions).Clear());
         Assert.Throws<NotSupportedException>(() => ((ICollection<string>)quiz.Questions[0].Options).Add("Injected"));
      });
   }

   [Test]
   public void LQ03_Invalid_quiz_or_question_arguments_are_rejected()
   {
      var validQuestion = new LearnerCourseQuizQuestion("Valid?", new[] { "Yes", "No" });

      Assert.Multiple(() =>
      {
         Assert.Throws<ArgumentOutOfRangeException>(() => new LearnerCourseQuiz(0, "Title", new[] { validQuestion }));
         Assert.Throws<ArgumentOutOfRangeException>(() => new LearnerCourseQuiz(-5, "Title", new[] { validQuestion }));
         Assert.Throws<ArgumentNullException>(() => new LearnerCourseQuiz(1, null!, new[] { validQuestion }));
         Assert.Throws<ArgumentException>(() => new LearnerCourseQuiz(1, "   ", new[] { validQuestion }));
         Assert.Throws<ArgumentNullException>(() => new LearnerCourseQuiz(1, "Title", null!));
         Assert.Throws<ArgumentException>(() => new LearnerCourseQuiz(1, "Title", Array.Empty<LearnerCourseQuizQuestion>()));
         Assert.Throws<ArgumentException>(() => new LearnerCourseQuiz(1, "Title", new LearnerCourseQuizQuestion[] { validQuestion, null! }));

         Assert.Throws<ArgumentNullException>(() => new LearnerCourseQuizQuestion(null!, new[] { "A", "B" }));
         Assert.Throws<ArgumentException>(() => new LearnerCourseQuizQuestion("  ", new[] { "A", "B" }));
         Assert.Throws<ArgumentNullException>(() => new LearnerCourseQuizQuestion("Prompt?", null!));
         Assert.Throws<ArgumentException>(() => new LearnerCourseQuizQuestion("Prompt?", new[] { "OnlyOne" }));
         Assert.Throws<ArgumentException>(() => new LearnerCourseQuizQuestion("Prompt?", new[] { "Valid", " " }));
         Assert.Throws<ArgumentException>(() => new LearnerCourseQuizQuestion("Prompt?", new string[] { "Valid", null! }));
      });
   }

   [Test]
   public void LQ04_Public_contract_is_sealed_immutable_and_isolated_from_domain_entities_and_answer_keys()
   {
      var quizType = typeof(LearnerCourseQuiz);
      var questionType = typeof(LearnerCourseQuizQuestion);
      var quizProperties = quizType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
      var questionProperties = questionType.GetProperties(BindingFlags.Public | BindingFlags.Instance);

      var sample = new LearnerCourseQuiz(5, "Contract Quiz", new[]
      {
         new LearnerCourseQuizQuestion("Which layer?", new[] { "Core", "Infrastructure", "Api" })
      });
      var json = JsonSerializer.Serialize(sample);
      using var document = JsonDocument.Parse(json);

      Assert.Multiple(() =>
      {
         Assert.That(quizType.IsSealed, Is.True);
         Assert.That(questionType.IsSealed, Is.True);
         Assert.That(typeof(BaseEntity).IsAssignableFrom(quizType), Is.False);
         Assert.That(typeof(BaseEntity).IsAssignableFrom(questionType), Is.False);
         Assert.That(quizType.GetFields(BindingFlags.Public | BindingFlags.Instance), Is.Empty);
         Assert.That(questionType.GetFields(BindingFlags.Public | BindingFlags.Instance), Is.Empty);

         Assert.That(quizProperties.All(p => p.SetMethod is null), Is.True);
         Assert.That(questionProperties.All(p => p.SetMethod is null), Is.True);

         Assert.That(quizProperties.Select(p => p.Name).OrderBy(n => n), Is.EqualTo(new[]
         {
            nameof(LearnerCourseQuiz.Questions),
            nameof(LearnerCourseQuiz.QuizId),
            nameof(LearnerCourseQuiz.Title)
         }));
         Assert.That(questionProperties.Select(p => p.Name).OrderBy(n => n), Is.EqualTo(new[]
         {
            nameof(LearnerCourseQuizQuestion.Options),
            nameof(LearnerCourseQuizQuestion.Prompt)
         }));

         Assert.That(quizProperties.Any(p => p.PropertyType == typeof(CourseQuiz)
            || p.PropertyType == typeof(CourseQuizQuestion)), Is.False);
         Assert.That(questionProperties.Any(p => p.PropertyType == typeof(CourseQuiz)
            || p.PropertyType == typeof(CourseQuizQuestion)), Is.False);

         Assert.That(document.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n),
            Is.EqualTo(new[] { "Questions", "QuizId", "Title" }));
         Assert.That(document.RootElement.GetProperty("Questions")[0].EnumerateObject().Select(p => p.Name).OrderBy(n => n),
            Is.EqualTo(new[] { "Options", "Prompt" }));
      });
   }
}
