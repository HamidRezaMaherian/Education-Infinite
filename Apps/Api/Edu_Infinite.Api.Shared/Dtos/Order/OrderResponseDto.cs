namespace Edu_Infinite.Api.Shared.Dtos.Order
{
   public class OrderResponseDto
   {
      public string Id { get; set; }
      public Guid BasketId { get; set; }
      public decimal TotalPrice { get; set; }
   }
}
