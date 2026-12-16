# Checkout request retries

Send a non-empty UUID as `requestId` and distinct course UUIDs as `courseIds` to `POST /api/checkout/orders`. The authenticated buyer comes from the access token. The server calculates prices from the catalog when it first saves the order.

- A new request ID returns `201 Created` with the order ID.
- The same buyer, request ID and set of course IDs returns `200 OK` with the original order ID and preserves the original total. The order of the course IDs does not matter.
- Reusing a request ID for a different cart under the same buyer returns `409 Conflict`. Use a new request ID for an intentional new checkout.
- The request ID belongs to the authenticated buyer. The same UUID used by another buyer has its own result. The pending-order read still checks ownership and pending status.

The web cart saves the current request ID and course IDs in the tab's session storage before sending. If the response is lost, submit the same cart again in that tab. Reloading the page keeps the attempt. A confirmed response releases the attempt, so submitting again starts a new order. Changing the cart starts a new attempt. After a conflict, the cart keeps its items and the next submit uses a new request ID.

The database stores the request ID with the order and enforces a unique buyer/request pair. Orders created before this change have no replay ID. Closing the tab ends its automatic retry tracking.
