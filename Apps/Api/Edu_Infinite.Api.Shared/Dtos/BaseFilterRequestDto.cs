namespace Edu_Infinite.Api.Shared.Dtos
{
   public class BaseFilterRequestDto
   {
      public int PageSize { get; set; } = 1;
      public int PageNumber { get; set; } = 10;
   }
}
