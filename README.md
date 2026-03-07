# 🛒 E-Commerce API Platform

> A comprehensive e-commerce solution featuring a robust RESTful API built with **.NET 8**, complemented by a powerful admin dashboard for complete store management.

![.NET 8](https://img.shields.io/badge/.NET_8-512BD4?style=flat&logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?style=flat&logo=c-sharp&logoColor=white)
![React](https://img.shields.io/badge/React-20232A?style=flat&logo=react&logoColor=61DAFB)
![SQL Server](https://img.shields.io/badge/SQL_Server-CC2927?style=flat&logo=microsoft-sql-server&logoColor=white)
![JWT](https://img.shields.io/badge/JWT-000000?style=flat&logo=json-web-tokens&logoColor=white)
![Entity Framework Core](https://img.shields.io/badge/Entity_Framework_Core-512BD4?style=flat&logo=dotnet&logoColor=white)

---

## 📌 Overview

A production-grade e-commerce platform handling the complete shopping workflow: product browsing, cart management, secure checkout, order processing, and comprehensive business analytics — all backed by a secure, well-documented REST API.

---

## 🏗️ Architecture

```
ecommerce-api/
├── ECommerce.API/                   # .NET 8 Web API
│   ├── Controllers/
│   │   ├── ProductsController.cs
│   │   ├── CartController.cs
│   │   ├── OrdersController.cs
│   │   ├── AuthController.cs
│   │   └── AdminController.cs
│   ├── Middleware/
│   │   ├── JwtMiddleware.cs
│   │   └── ExceptionMiddleware.cs
│   └── Program.cs
│
├── ECommerce.Core/                  # Business Logic
│   ├── Entities/
│   │   ├── Product.cs
│   │   ├── Cart.cs
│   │   ├── Order.cs
│   │   └── User.cs
│   ├── Interfaces/
│   ├── Services/
│   └── DTOs/
│
├── ECommerce.Infrastructure/        # Data & External Services
│   ├── Data/
│   │   └── ECommerceDbContext.cs
│   ├── Repositories/
│   └── Migrations/
│
└── ecommerce-dashboard/             # React Admin Dashboard
    ├── src/
    │   ├── pages/
    │   │   ├── Dashboard.jsx
    │   │   ├── Products.jsx
    │   │   ├── Orders.jsx
    │   │   └── Analytics.jsx
    │   └── components/
    └── package.json
```

---

## ✨ Features

### Complete E-Commerce API
- Full product catalog with filtering, sorting, and search
- Shopping cart management (add, update, remove, clear)
- Secure checkout with order placement
- Order history and status tracking
- Product reviews and ratings

### Authentication & Security
- JWT-based authentication
- Role-based authorization (Customer / Admin)
- Refresh token rotation
- Password hashing (BCrypt)
- Rate limiting on sensitive endpoints

### Admin Dashboard (React)
- Real-time inventory management
- Order processing and fulfillment tracking
- Customer management
- Revenue analytics and business KPIs
- Low-stock alerts and reorder notifications

### Database Design
- Efficient SQL Server schema with EF Core
- Optimized queries with eager/lazy loading
- Database-level constraints for data integrity
- Soft deletes for order history preservation

---

## 🔐 API Documentation

### Authentication
```
POST /api/auth/register     Register new customer
POST /api/auth/login        Login and receive JWT token
POST /api/auth/refresh      Refresh access token
```

### Products
```
GET    /api/products              List all products (paginated)
GET    /api/products/{id}         Get product details
GET    /api/products/search       Search products
POST   /api/products              Create product [Admin]
PUT    /api/products/{id}         Update product [Admin]
DELETE /api/products/{id}         Delete product [Admin]
```

### Cart
```
GET    /api/cart                  Get current user's cart
POST   /api/cart/items            Add item to cart
PUT    /api/cart/items/{id}       Update item quantity
DELETE /api/cart/items/{id}       Remove item from cart
DELETE /api/cart                  Clear cart
```

### Orders
```
POST   /api/orders                Place order from cart
GET    /api/orders                Get user's order history
GET    /api/orders/{id}           Get order details
PUT    /api/orders/{id}/status    Update order status [Admin]
```

---

## 🚀 Getting Started

### Prerequisites
- .NET 8 SDK
- SQL Server 2019+
- Node.js 18+

### Backend Setup
```bash
git clone https://github.com/hebaelsheikh/ecommerce-api.git
cd ecommerce-api

dotnet restore

# Configure appsettings.json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.;Database=ECommerceDB;Trusted_Connection=True;"
  },
  "JwtSettings": {
    "SecretKey": "your-secret-key-here",
    "ExpiryMinutes": 60
  }
}

dotnet ef database update
dotnet run --project ECommerce.API
# Swagger UI: https://localhost:5001/swagger
```

### Frontend Setup
```bash
cd ecommerce-dashboard
npm install
npm start
# Navigate to http://localhost:3000
```

---

## 🧱 Design Patterns Used

| Pattern | Where Applied |
|---|---|
| Repository Pattern | Data access layer abstraction |
| Unit of Work | Transaction management |
| CQRS | Separating read/write operations |
| DTO Pattern | API request/response mapping |
| Middleware Pipeline | Cross-cutting concerns (auth, logging, errors) |

---

## 🧠 Skills Demonstrated

- .NET 8 Web API development
- JWT authentication with refresh tokens
- Entity Framework Core (code-first migrations)
- Clean Architecture principles
- RESTful API design & Swagger documentation
- React.js for admin dashboard
- SQL Server query optimization
- Role-based access control

---

## 👩‍💻 Author

**Heba Elsheikh** — Full-Stack .NET Developer & Solution Architect  
📧 hebaelsheikh1994@gmail.com  
🔗 [linkedin.com/in/hebaelsheikh](https://www.linkedin.com/in/hebaelsheikh)
