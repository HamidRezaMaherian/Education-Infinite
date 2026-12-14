using Edu_Infinite.Course.Core.Aggregates.Course.Events;
using Edu_Infinite.Course.Core.Aggregates.Course.Validators;
using Edu_Infinite.SharedKernel;
using FluentValidation;

namespace Edu_Infinite.Course.Core.Aggregates.Course
{
   public class CourseSection : BaseEntity<int>
   {
      private readonly CourseSectionValidator _validator = new();
      public CourseSection(string name, Guid definitionId = default)
      {
         //_validator.ValidateAndThrow(this);
         Name = name;
         DefinitionId = definitionId;
      }
      public CourseSection(int id, string name, Guid definitionId = default) : this(name,definitionId)
      {
         Id = id;
      }
      public Guid DefinitionId { get; internal set; }
      public string Name { get; private set; }
      public ICollection<CourseContent> Contents { get; private set; } = new List<CourseContent>();

      private readonly List<CourseQuiz> _quizzes = new();
      public IReadOnlyCollection<CourseQuiz> Quizzes => _quizzes.AsReadOnly();

      private readonly List<CourseAssignment> _assignments = new();
      public IReadOnlyCollection<CourseAssignment> Assignments => _assignments.AsReadOnly();

      public void AddQuiz(CourseQuiz quiz)
      {
         quiz.SectionId = Id;
         _quizzes.Add(quiz);
      }

      public void AddAssignment(CourseAssignment assignment)
      {
         assignment.SectionId = Id;
         _assignments.Add(assignment);
      }

      internal void ApplyDraftEdit(CourseDraftSectionEdit edit)
      {
         ArgumentException.ThrowIfNullOrWhiteSpace(edit.Name);
         if (edit.Name.Length > 200)
            throw new ArgumentException("The section name cannot exceed 200 characters.", nameof(edit));

         var media = FindExisting(Contents, edit.Media);
         var quiz = FindExisting(Quizzes, edit.Quiz);
         var assignment = FindExisting(Assignments, edit.Assignment);

         if (edit.Media is not null)
         {
            ArgumentException.ThrowIfNullOrWhiteSpace(edit.Media.Title);
            ArgumentNullException.ThrowIfNull(edit.Media.Content);
            if (media is null)
               AddContent(edit.Media);
            else
               media.ApplyDraftEdit(edit.Media);
         }

         if (edit.Quiz is not null)
         {
            if (quiz is null)
               AddQuiz(edit.Quiz);
            else
               quiz.ApplyDraftEdit(edit.Quiz);
         }

         if (edit.Assignment is not null)
         {
            if (assignment is null)
               AddAssignment(edit.Assignment);
            else
               assignment.ApplyDraftEdit(edit.Assignment);
         }

         Name = edit.Name;
      }

      private static T? FindExisting<T>(IEnumerable<T> items, T? edit) where T : BaseEntity<int>
      {
         if (edit is null || edit.Id == 0)
            return null;

         return items.SingleOrDefault(i => i.Id == edit.Id)
            ?? throw new ArgumentException("The content does not belong to this section.", nameof(edit));
      }

      public void AddContent(CourseContent content)
      {
         content.SectionId = Id;
         Contents.Add(content);
         _events.Add(new ContentAddedEvent(Id, content));
      }
   }
}