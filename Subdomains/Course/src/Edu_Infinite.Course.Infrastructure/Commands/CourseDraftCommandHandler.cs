using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Interfaces;
using Edu_Infinite.Course.Core.Specs;
using MediatR;

namespace Edu_Infinite.Course.Infrastructure.Commands
{
   internal record CreateCourseDraft(CourseDraftDetails Details, string InstructorUserName) : IRequest<Guid>;

   internal record EditCourseDraft(Guid CourseId, CourseDraftDetails? Details = null,
      CourseDraftSectionEdit? Section = null) : IRequest<bool>;

   internal record PublishCourseDraft(Guid CourseId) : IRequest<bool>;

   internal class CourseDraftCommandHandler : IRequestHandler<CreateCourseDraft, Guid>, IRequestHandler<EditCourseDraft, bool>,
      IRequestHandler<PublishCourseDraft, bool>
   {
      private readonly ICourseRepository repository;

      public CourseDraftCommandHandler(ICourseRepository repository)
      {
         this.repository = repository;
      }

      public async Task<Guid> Handle(CreateCourseDraft request, CancellationToken cancellationToken)
      {
         var draft = CourseDefinition.CreateDraft(request.Details, request.InstructorUserName);
         await repository.AddAsync(draft, cancellationToken);
         return draft.Id;
      }

      public async Task<bool> Handle(PublishCourseDraft request, CancellationToken cancellationToken)
      {
         var draft = await repository.SingleOrDefaultAsync(new GetCourseDraftSpec(request.CourseId), cancellationToken);
         if (draft is null)
            return false;

         draft.Publish();
         await repository.SaveChangesAsync(cancellationToken);
         return true;
      }

      public async Task<bool> Handle(EditCourseDraft request, CancellationToken cancellationToken)
      {
         var draft = await repository.SingleOrDefaultAsync(new GetCourseDraftSpec(request.CourseId), cancellationToken);
         if (draft is null)
            return false;

         draft.EditDraft(request.Details, request.Section);
         await repository.SaveChangesAsync(cancellationToken);
         return true;
      }
   }
}
