using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Edu_Infinite.Api.Shared.Dtos.Order
{
   public class CreateOrderDto
   {
      public ICollection<OrderItemDto> OrderItems { get; set; }
   }
}
