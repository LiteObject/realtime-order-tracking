# Realtime Order Tracking (Server-Sent Events Demo)

An educational ASP.NET Core 9.0 Web API that showcases how Server-Sent Events (SSE) enable responsive, realtime dashboards without client-side polling. The backend simulates a fulfillment pipeline while a vanilla JavaScript frontend renders live activity, statistics, and notifications.

## Features

- **SSE-powered live updates** from `/api/orders/stream` with heartbeat keep-alives and graceful disconnect handling.
- **In-memory order service** with automatic status progression (Pending → Processing → Shipped → Delivered) and manual overrides.
- **Repository-driven order store** (`IOrderRepository`) with a pluggable in-memory implementation that can later be swapped for a database.
- **Background seeding worker** that creates demo orders at random intervals to keep the dashboard active.
- **Vanilla JS dashboard** (located in `wwwroot/index.html`) with animated cards, toast notifications, status badges, and responsive layout.
- **DTO-based API contract** that keeps transport models stable even if domain internals change.
- **Comprehensive logging** and XML-documented API surface, surfaced in Swagger UI when running in Development mode.

## Prerequisites

- [.NET SDK 9.0 preview](https://dotnet.microsoft.com/download/dotnet) or newer (the project targets `net9.0`).
- Modern web browser (Chrome, Edge, Firefox, or Safari) with SSE support.

> If you do not have .NET 9.0 installed yet, adjust the `TargetFramework` in `RealtimeOrderTracking.csproj` to a locally available version (e.g., `net8.0`).

## Getting Started

1. **Restore packages**
   ```pwsh
   dotnet restore
   ```
2. **Run the application**
   ```pwsh
   dotnet run
   ```
3. **Open the dashboard**
   Navigate to `https://localhost:5001` (or the HTTP port shown in the console). The landing page automatically connects to the SSE stream and displays live order activity.

Swagger UI is available at `/swagger` when running in `Development` environment.

## API Surface

All JSON responses from the controller are shaped via `OrderDto` (`Models/Dtos/OrderDto.cs`), keeping the external contract stable even when domain models evolve.

| Method | Route | Description |
|--------|-------|-------------|
| `GET`  | `/api/orders` | Returns all orders currently tracked in memory. |
| `POST` | `/api/orders` | Creates an order and queues automatic lifecycle progression. |
| `PATCH`| `/api/orders/{id}/status` | Manually overrides an order status. |
| `GET`  | `/api/orders/stream` | SSE endpoint streaming JSON payloads (`data: {json}\n\n`). |

### Example Requests

Create an order:
```http
POST /api/orders HTTP/1.1
Content-Type: application/json

{
  "customerName": "Taylor Morgan",
  "product": "Smart Desk Lamp"
}
```

Override a status:
```http
PATCH /api/orders/5f1c138c9c744f5fba88b4b5f51c0d23/status HTTP/1.1
Content-Type: application/json

{
  "status": "Shipped"
}
```

Subscribe to the stream with `curl`:
```pwsh
curl https://localhost:5001/api/orders/stream
```
You will receive Server-Sent Events in the form `data: {json}\n\n` with keep-alive comments every 15 seconds.

## Architecture Overview

- **OrderService (`Services/OrderService.cs`)** orchestrates order lifecycle progression and fan-out notifications while delegating persistence to a repository.
- **Order repository (`Repositories/*`)** exposes `IOrderRepository` plus an in-memory implementation so the data layer can be swapped without touching higher layers.
- **SSE Endpoint (`Program.cs`)** configures headers required by the SSE spec, flushes the response stream on every write, emits heartbeat comments, and gracefully tears down when the client disconnects.
- **Background Seeder (`Services/OrderSeederService.cs`)** uses `BackgroundService` to periodically create 1–2 demo orders, ensuring connected clients see activity without manual input.
- **Frontend (`wwwroot/`)** is delivered directly by ASP.NET Core static-file middleware. `app.js` uses `EventSource` for realtime updates, while `styles.css` provides a responsive neon-on-dark aesthetic with status-driven color coding.

## SSE, WebSockets, and SignalR

- **Server-Sent Events (this demo)**: One-way push from server to browser over plain HTTP. Ideal when clients only need to receive updates (dashboards, tickers, notifications). Lightweight, auto-reconnect handled by `EventSource`, but cannot send messages from browser back on the same channel.
- **Raw WebSockets**: Full-duplex channel over a single TCP connection. Best when both sides need low-latency bidirectional messaging (multiplayer games, collaborative editors). Requires custom client/server plumbing and proxies that support the WebSocket upgrade handshake.
- **SignalR**: High-level abstraction that chooses the best transport (WebSockets, SSE, or long polling) automatically. Adds automatic fallbacks, connection management, groups, and hub APIs. Great for chat apps or collaborative tools where you want two-way messaging without managing protocols yourself.

If your scenario is push-only from the server, SSE offers the simplest implementation. Move up to SignalR or WebSockets when you need two-way communication, binary payloads, or fine-grained control over the transport.

## Error Handling & Logging

- All controller actions validate incoming payloads and return RFC-7807 validation responses via `ValidationProblem` when model binding fails.
- The SSE pipeline catches and logs unexpected exceptions while keeping the connection alive when possible. Each background task wraps delays in cancellation-aware blocks.
- Logging is emitted via `ILogger` throughout services to trace lifecycle events (`OrderService` and `OrderSeederService`).
- A global exception middleware (`Middleware/GlobalExceptionHandlingMiddleware.cs`) converts unhandled errors into `problem+json` responses with trace IDs for easier diagnostics.

## Frontend Behavior

- Orders animate on update, with status badges colored as: Pending (yellow), Processing (blue), Shipped (orange), Delivered (green).
- Toast notifications announce newly created orders and status changes.
- The dashboard maintains an activity feed, live statistics, and relative timestamps that refresh every few seconds.
- A form enables manual order creation; manual status overrides can be issued through the PATCH endpoint or via REST clients / CLI tools.

## Testing the Demo

1. Open the dashboard in **multiple browser tabs** or windows (same origin).
2. Watch as background-generated orders appear simultaneously in every tab, confirming that SSE broadcasts are fan-out capable.
3. Use the **Create Order** form in one tab and observe immediate updates in the others.
4. Optionally, issue manual status changes via `PATCH` requests (Postman, `curl`, REST Client extensions) to see synchronized activity feed entries.

Because SSE connections are long-lived, ensure proxies or API gateways in front of the app permit streaming responses and disable response buffering for production scenarios.

## Repository Layout

```
Controllers/          // REST API surface
Models/               // Order model and request DTOs
Services/             // Order service + background seeder + event args
wwwroot/              // Static frontend (index.html, app.js, styles.css)
Program.cs            // Application bootstrap, SSE endpoint, middleware
RealtimeOrderTracking.csproj
```

## Next Steps

- Swap the in-memory store for a persistent database.
- Authenticate SSE connections before streaming updates.
- Add dashboards or analytics for historical order data.

Enjoy exploring server-push workflows without websockets!
