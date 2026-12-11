using Edu_Infinite.Api.Shared.Constants;

namespace Edu_Infinite.Api.Shared.Dtos.Order
{
	public class PaymentDefinition
	{
		public long TrackingNumber { get; set; }

		public bool GenerateTrackingNumberAutomatically { get; set; } = true;

		public decimal Amount { get; set; }

		public Gateways SelectedGateway { get; set; } = Gateways.ParbadVirtual;

	}
}
