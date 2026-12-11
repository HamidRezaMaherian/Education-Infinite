using Edu_Infinite.SharedKernel;
using MediatR;

namespace Edu_Infinite.Api.Services
{
   internal class GeneralEntityEventPublisher : IEntityEventPublisher
   {
      private readonly IMediator mediator;

      public GeneralEntityEventPublisher(IMediator mediator)
      {
         this.mediator = mediator;
      }
      public async Task Publish<T>(T entity) where T : BaseEntity
      {
         foreach (var item in entity.Events)
         {
            if (item is ITransactionRequest<T>)
            {
               var res = await mediator.Send((item as ITransactionRequest<T>)!);
               if (res.IsSuccessfull)
               {
                  _ = mediator.Publish(res.Model);
               }
            }
            else
               _ = mediator.Publish(item);
         }
      }
   }
}
