# Distributed Order Management

A distributed order management system made of **three independent applications** that communicate over the network:

- a **Web client** in HTML, CSS and vanilla JavaScript;
- a **REST API** in **ASP.NET Core (C# / .NET 10)** that manages products and orders;
- a **gRPC service** in **Python** that calculates order totals.

The Web client talks only to the REST API (HTTP/JSON). Whenever an order is created or changed, the API asks the Python service to calculate its subtotal, discount and total over **gRPC / Protocol Buffers**. The calculation never happens in the browser or in the API.


---

## Architecture

```mermaid
flowchart LR
    B[Browser<br/>HTML + CSS + JS] -- "HTTP / JSON<br/>fetch()" --> API[REST API<br/>ASP.NET Core<br/>:7128]
    API -- "gRPC / Protobuf" --> G[Order Calculator<br/>Python gRPC<br/>:50051]
    W[WebClient host<br/>ASP.NET Core static files<br/>:7063] -. serves page .-> B
```

| Component | Technology | Responsibility |
|---|---|---|
| `WebClient` | HTML, CSS, JavaScript (`fetch`), served by a minimal ASP.NET Core app | User interface: product catalog and order CRUD, without page reloads |
| `OrderManagementAPI` | ASP.NET Core controllers, `Grpc.Net.Client` | Products and orders in memory, validation, HTTP status codes, gRPC client |
| `gRPC service` | Python, `grpcio` | Calculates subtotal, 10 % discount and total, validates its input |

---

## How an order is created

```mermaid
sequenceDiagram
    participant C as Web client
    participant A as REST API
    participant G as gRPC service (Python)

    C->>A: POST /api/orders {customerName, items}
    A->>A: Validate input and look up unit prices
    alt invalid data
        A-->>C: 400 / 409
    else valid
        A->>G: CalculateOrder(unit prices, quantities)
        alt service unavailable
            G--xA: UNAVAILABLE
            A-->>C: 503 (order is not saved)
        else calculated
            G-->>A: subtotal, discount, total
            A->>A: Save order (thread-safe)
            A-->>C: 201 Created + order
        end
    end
```

Updating an order follows the same flow: new products or quantities always trigger a **new calculation** in the gRPC service before anything is changed.

---

## Business rules

- An order needs a customer name and **at least one item**.
- Every item must reference an **existing product** with a **quantity greater than zero**.
- The same product cannot appear twice in one order (`409 Conflict`); quantities must be combined into a single line.
- Unit prices always come from the **server-side catalog**, never from the client.
- The gRPC service applies a **10 % discount when the subtotal is 100 € or more**.
- All money values are **rounded to two decimal places**.

---

## Key design decisions

| Problem | Solution |
|---|---|
| Products and orders are shared by all concurrent HTTP requests | In-memory collections registered as **singletons**, with every read and write protected by a **`Mutex`** |
| An order must never be saved with missing totals | The API calls the gRPC service **before** saving; if the call fails, nothing is stored or changed |
| The calculation service may be down | `RpcException` with status `Unavailable` is caught and mapped to **`503 Service Unavailable`**, so the API keeps running |
| Invalid data sent to the calculator | The Python service validates its input and returns the gRPC status **`INVALID_ARGUMENT`** with a clear message |
| One contract shared by C# and Python | The same `order_calculator.proto` is used to generate the C# client (`Grpc.Tools`) and the Python server stubs |
| The API may be offline | The Web client catches network errors and shows a readable message instead of failing silently |

---

## gRPC contract

```proto
service OrderCalculator {
    rpc CalculateOrder (OrderCalculationRequest) returns (OrderCalculationResponse);
}

message OrderCalculationRequest  { repeated CalculationItem items = 1; }
message CalculationItem          { double unit_price = 1; int32 quantity = 2; }
message OrderCalculationResponse { double subtotal = 1; double discount = 2; double total = 3; }
```

---

## REST API

| Method | Endpoint | Description | Status codes |
|---|---|---|---|
| `GET` | `/api/products` | List all products | 200 |
| `GET` | `/api/products/{id}` | Get a product | 200, 400, 404 |
| `GET` | `/api/orders` | List all orders | 200 |
| `GET` | `/api/orders/{id}` | Get an order | 200, 400, 404 |
| `POST` | `/api/orders` | Create an order (calculated via gRPC) | 201, 400, 409, 503 |
| `PUT` | `/api/orders/{id}` | Change customer, products or quantities (recalculated via gRPC) | 200, 400, 404, 409, 503 |
| `DELETE` | `/api/orders/{id}` | Delete an order | 204, 400, 404 |

Example request:

```http
POST /api/orders
Content-Type: application/json

{
  "customerName": "João Silva",
  "items": [
    { "productId": 1, "quantity": 1 },
    { "productId": 3, "quantity": 1 }
  ]
}
```

Response (`201 Created`):

```json
{
  "id": 1,
  "customerName": "João Silva",
  "createdAt": "2026-11-10T14:32:05",
  "updatedAt": null,
  "items": [
    { "productId": 1, "quantity": 1, "unitPrice": 850.00 },
    { "productId": 3, "quantity": 1, "unitPrice": 120.00 }
  ],
  "subtotal": 970.00,
  "discount": 97.00,
  "total": 873.00
}
```

`OrderManagementAPI.http` contains ready-to-run requests for every endpoint, including all the error cases (400, 404, 409 and 503).

---

## Getting started

### Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Python 3.10+
- A trusted ASP.NET Core development certificate: `dotnet dev-certs https --trust`

Start the three components in **separate terminals**.

### 1. gRPC service (Python)

```bash
cd "gRPC service"
pip install "grpcio>=1.85.1" "protobuf>=7.35.1"
python order_calculator_server.py
```

It listens on `localhost:50051`.

### 2. REST API (ASP.NET Core)

```bash
cd OrderManagementAPI/OrderManagementAPI
dotnet run --launch-profile https
```

It listens on `https://localhost:7128` (and `http://localhost:5236`). The gRPC address is set in `appsettings.json` (`GrpcServices:OrderCalculatorUrl`).

### 3. Web client

```bash
cd WebClient/WebClient
dotnet run --launch-profile https
```

Open `https://localhost:7063`.

> If the browser blocks the requests, open `https://localhost:7128/api/products` once and accept the development certificate.

### Try the failure handling

Stop the Python service and create an order: the API answers **503** with a clear message, the order is not saved and the API keeps running.

---

## Project structure

```
DistributedOrderManagement/
├── gRPC service/                  # Python gRPC server
│   ├── order_calculator.proto
│   ├── order_calculator_server.py
│   └── order_calculator_pb2*.py   # Generated stubs
├── OrderManagementAPI/            # ASP.NET Core REST API
│   └── OrderManagementAPI/
│       ├── Controllers/           # Products and Orders
│       ├── Models/                # Product, Order, OrderItem
│       ├── Data/                  # Thread-safe in-memory storage
│       ├── Protos/                # Same .proto, used to generate the C# client
│       └── OrderManagementAPI.http
└── WebClient/                     # Static Web client
    └── WebClient/wwwroot/         # index.html, style.css, script.js
```

---

## Tech stack

**REST API:** C# · ASP.NET Core (.NET 10) · Controllers · Grpc.Net.Client · Google.Protobuf
**Calculation service:** Python · gRPC (`grpcio`) · Protocol Buffers
**Web client:** HTML · CSS · JavaScript (`fetch`)
