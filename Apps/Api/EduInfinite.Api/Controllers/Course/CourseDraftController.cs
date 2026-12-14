using Ardalis.Specification;
using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Specs;
using Edu_Infinite.Course.Infrastructure.Commands;
using Edu_Infinite.SharedKernel;
using Edu_Infinite.SharedKernel.ValueObjects;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Edu_Infinite.Api.Controllers.Course
{
   [ApiController]
   [Authorize(Policy = CourseDraftAccess.Policy)]
   [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
   [Route("api/admin/course-drafts")]
   public class CourseDraftController : ControllerBase
   {
      private readonly ISender _sender;
      private readonly IQueryRepository<CourseDefinition> _repository;

      public CourseDraftController(ISender sender, IQueryRepository<CourseDefinition> repository)
      {
         _sender = sender;
         _repository = repository;
      }

      [HttpGet]
      public async Task<IReadOnlyList<CourseDraftSummary>> List([FromQuery] int page, CancellationToken cancellationToken)
      {
         var drafts = await _repository.ListAsync(new DraftListSpec(page), cancellationToken);
         return drafts.Select(i => new CourseDraftSummary(i.Id, i.Name)).ToArray();
      }

      [HttpGet("{id:guid}")]
      public async Task<ActionResult<CourseDraftDto>> Get(Guid id, CancellationToken cancellationToken)
      {
         var draft = await _repository.SingleOrDefaultAsync(new GetCourseDraftSpec(id), cancellationToken);
         if (draft is null)
            return NotFound();

         return new CourseDraftDto(draft.Id, new CourseDraftInput
         {
            Name = draft.Name, ShortDescription = draft.ShortDescription, Description = draft.Description,
            FullPrice = draft.FullPrice, CategoryId = draft.CategoryId, InstructorUserName = draft.InstructorUserName,
            MainImage = draft.MainImage.ToString(), IntroVideo = draft.IntroVideo.ToString(), Level = draft.Level
         }, draft.Sections.Select(i => new CourseDraftSection(i.Id, i.Name, ReadActivities(i))).ToArray());
      }

      [HttpPost]
      public async Task<ActionResult<Guid>> Create(CourseDraftInput input, CancellationToken cancellationToken)
      {
         if (string.IsNullOrWhiteSpace(input.InstructorUserName))
            ModelState.AddModelError(nameof(input.InstructorUserName), "An instructor is required.");

         if (!TryGetDetails(input, out var details))
            return ValidationProblem(ModelState);

         var id = await _sender.Send(new CreateCourseDraft(details!, input.InstructorUserName), cancellationToken);
         return CreatedAtAction(nameof(Get), new { id }, id);
      }

      [HttpPut("{id:guid}")]
      public async Task<IActionResult> Edit(Guid id, CourseDraftInput input, CancellationToken cancellationToken)
      {
         if (!TryGetDetails(input, out var details))
            return ValidationProblem(ModelState);

         return await _sender.Send(new EditCourseDraft(id, details), cancellationToken) ? NoContent() : NotFound();
      }

      [HttpPost("{id:guid}/publish")]
      public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
      {
         try
         {
            return await _sender.Send(new PublishCourseDraft(id), cancellationToken) ? NoContent() : NotFound();
         }
         catch (ValidationException error)
         {
            foreach (var failure in error.Errors)
               ModelState.AddModelError(failure.PropertyName, failure.ErrorMessage);

            return ValidationProblem(ModelState);
         }
      }

      [HttpPut("{id:guid}/sections")]
      public async Task<IActionResult> SaveSection(Guid id, CourseDraftSectionName input, CancellationToken cancellationToken)
      {
         try
         {
            var edit = new CourseDraftSectionEdit(input.Id == 0 ? null : input.Id, input.Name);
            return await _sender.Send(new EditCourseDraft(id, Section: edit), cancellationToken) ? NoContent() : NotFound();
         }
         catch (Exception error) when (error is ArgumentException or ValidationException)
         {
            ModelState.AddModelError(nameof(input.Name), error.Message);
            return ValidationProblem(ModelState);
         }
      }

      [HttpPut("{id:guid}/sections/{sectionId:int}/activities")]
      public async Task<IActionResult> SaveActivity(Guid id, int sectionId, CourseDraftActivity input, CancellationToken cancellationToken)
      {
         var draft = await _repository.SingleOrDefaultAsync(new GetCourseDraftSpec(id), cancellationToken);
         var section = draft?.Sections.SingleOrDefault(i => i.Id == sectionId);
         if (section is null)
            return NotFound();

         try
         {
            var edit = input.Kind switch
            {
               CourseDraftActivityKind.Document when IsMediaUrl(input.Url) =>
                  new CourseDraftSectionEdit(sectionId, section.Name, new CourseDocumentContent(0, input.Title, new Blob(input.Url)) { Id = input.Id }),
               CourseDraftActivityKind.Video when IsMediaUrl(input.Url) =>
                  new CourseDraftSectionEdit(sectionId, section.Name, new CourseVideoContent(0, input.Title, new Blob(input.Url), input.Size) { Id = input.Id }),
               CourseDraftActivityKind.Quiz =>
                  new CourseDraftSectionEdit(sectionId, section.Name, Quiz: new CourseQuiz(input.Title,
                     ReadQuestions(input)) { Id = input.Id }),
               CourseDraftActivityKind.Assignment =>
                  new CourseDraftSectionEdit(sectionId, section.Name, Assignment: new CourseAssignment(input.Title, input.Instructions) { Id = input.Id }),
               _ => throw new ArgumentException("A supported media URL is required.")
            };
            return await _sender.Send(new EditCourseDraft(id, Section: edit), cancellationToken) ? NoContent() : NotFound();
         }
         catch (Exception error) when (error is ArgumentException or ValidationException)
         {
            ModelState.AddModelError(nameof(input.Title), error.Message);
            return ValidationProblem(ModelState);
         }
      }

      private static CourseQuizQuestion[] ReadQuestions(CourseDraftActivity input)
      {
         if (input.Questions is null || input.Questions.Any(i => i is null || string.IsNullOrWhiteSpace(i.Options)))
            throw new ArgumentException("Quiz questions and options are required.", nameof(input));

         return input.Questions.Select(i => new CourseQuizQuestion(i.Prompt,
            i.Options.Trim().Replace("\r\n", "\n").Split('\n'),
            i.CorrectOption - 1)).ToArray();
      }

      private static CourseDraftActivity[] ReadActivities(CourseSection section) =>
         section.Contents.OrderBy(i => i.Id).Select(i => new CourseDraftActivity
         {
            Id = i.Id, Title = i.Title, Url = i.Content.ToString(), Size = i.Size,
            Kind = i is CourseVideoContent ? CourseDraftActivityKind.Video : CourseDraftActivityKind.Document
         }).Concat(section.Quizzes.OrderBy(i => i.Id).Select(i => new CourseDraftActivity
         {
            Id = i.Id, Title = i.Title, Kind = CourseDraftActivityKind.Quiz,
            Questions = i.Questions.Select(q => new CourseDraftQuestion
            {
               Prompt = q.Prompt, Options = string.Join("\n", q.Options), CorrectOption = q.CorrectOptionIndex + 1
            }).ToList()
         })).Concat(section.Assignments.OrderBy(i => i.Id).Select(i => new CourseDraftActivity
         {
            Id = i.Id, Title = i.Title, Instructions = i.Instructions, Kind = CourseDraftActivityKind.Assignment
         })).ToArray();

      private bool TryGetDetails(CourseDraftInput input, out CourseDraftDetails? details)
      {
         if (input.CategoryId == Guid.Empty)
            ModelState.AddModelError(nameof(input.CategoryId), "A category is required.");
         if (!IsMediaUrl(input.MainImage))
            ModelState.AddModelError(nameof(input.MainImage), "An HTTP or HTTPS URL is required.");
         if (!IsMediaUrl(input.IntroVideo))
            ModelState.AddModelError(nameof(input.IntroVideo), "An HTTP or HTTPS URL is required.");

         details = ModelState.IsValid
            ? new CourseDraftDetails(input.Name, input.ShortDescription, input.Description, input.FullPrice,
               new Blob(input.MainImage), new Blob(input.IntroVideo), input.CategoryId, input.Level)
            : null;
         return details is not null;
      }

      private static bool IsMediaUrl(string value) =>
         Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

      private sealed class DraftListSpec : Specification<CourseDefinition>
      {
         public DraftListSpec(int page)
         {
            Query.Where(i => i.IsDraft).OrderBy(i => i.Name).ThenBy(i => i.Id)
               .Skip((Math.Clamp(page, 1, 10000) - 1) * 20).Take(21);
         }
      }
   }
}
