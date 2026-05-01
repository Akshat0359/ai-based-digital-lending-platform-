# Velocity Credit Domain



The Domain layer is the core of the Velocity Credit application, containing all business logic, entities, and domain rules. This layer has zero external dependencies and represents the heart of Clean Architecture.

## 📋 Overview

**Target Framework**: .NET 10  
**Layer**: Domain (Core/Innermost Layer)  
**Dependencies**: None (zero external dependencies)

## 🎯 Purpose

The Domain layer is responsible for:
- **Business Entities**: Core domain models (Product, User, Role)
- **Business Logic**: Domain rules and invariants
- **Value Objects**: Immutable domain concepts
- **Domain Abstractions**: Interfaces that define domain contracts
- **Enums & Constants**: Domain-specific enumerations and constants
- **Domain Extensions**: Helper methods for domain operations

## Recent updates

- `Document` now carries a nullable `RazorpayDocumentId` (format `doc_*`)
  for documents that have been mirrored into Razorpay storage. It is
  required before the document can be referenced as evidence for a Razorpay
  dispute contest.
- `FinancialStatementGenerator` now excludes both legacy `Transfer` and taxonomy `Transfer (Inter-Account)` categories from analytics aggregates to prevent transfer inflation in income/expense metrics.

## 🏗️ Architecture Principle

> **Independence**: The Domain layer should have **zero dependencies** on other layers, frameworks, or infrastructure concerns. It represents pure business logic.

```
┌─────────────────────────────┐
│     VelocityCredit.Domain            │
│  (No Dependencies)          │
│  - Pure business logic      │
│  - Framework-independent    │
└─────────────────────────────┘
        ↑ depends on
        │
┌───────┴─────────────────────┐
│   VelocityCredit.Application         │
│   (Uses domain entities)    │
└─────────────────────────────┘
    ↑ depends on
        │
┌───────┴─────────────────────┐
│   VelocityCredit.Infrastructure    │
│   (Persists domain entities)│
└─────────────────────────────┘
```

## 📦 Project Structure

```
VelocityCredit.Domain/
├── Abstractions/      # Domain interfaces
│   ├── Identity/
│   │   ├── IHasOwner.cs
│   │   ├── IHasSharedAccess.cs
│   │   ├── IPermissionService.cs
│   │   └── IRoleService.cs
│   ├── IAuditable.cs
│   └── ISoftDeletable.cs
├── Common/            # Base classes & value objects
│   ├── AuditLogEntity.cs
│   ├── BaseEntity.cs
│   ├── ChartDataPoint.cs
│   ├── DateRange.cs
│   └── MoneyConstants.cs
├── Constants/         # Domain constants
│   ├── CustomClaimTypes.cs
│   ├── PermissionNames.cs
│   ├── RoleNames.cs
│   ├── RolePermissions.cs
│   └── RolePermissionClaims.cs
├── Entities/          # Domain entities
│   ├── Admin/
│   │   ├── AdminAuditLog.cs
│   │   ├── AdminNotificationPreference.cs
│   │   ├── DashboardSnapshot.cs
│   │   ├── ReconciliationItem.cs
│   │   └── ReconciliationReport.cs
│   ├── AI/
│   ├── Analytics/
│   ├── Identity/
│   ├── Lending/
│   ├── Notifications/
│   ├── Payments/
│   └── Product.cs
├── Enums/             # Domain enumerations
│   ├── AdminAction.cs
│   ├── AdminAlertChannel.cs
│   ├── ChartPeriod.cs
│   ├── DashboardChartMetric.cs
│   ├── ReconciliationMatchStatus.cs
│   ├── ReconciliationReportStatus.cs
│   ├── ReconciliationResolution.cs
│   └── ... (existing enums)
├── Extensions/        # Domain extension methods
│   └── PermissionExtensions.cs
└── ValueObjects/      # Value objects
    └── PasswordPolicyOptions.cs
```

## 🔧 Key Components

### 1. Base Entity

**BaseEntity** provides common functionality for all domain entities:

```csharp
public abstract class BaseEntity : IAuditable, ISoftDeletable
{
  // Primary Key
    public Guid Id { get; set; } = Guid.NewGuid();

    // Auditing (IAuditable)
    public DateTime CreatedAtUtc { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? ModifiedAtUtc { get; set; }
    public string? ModifiedBy { get; set; }

    // Soft Delete (ISoftDeletable)
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public string? DeletedBy { get; set; }

    // Concurrency Control
    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
```

**Key Features**:
- **Guid Primary Key**: Globally unique identifiers
- **Automatic Auditing**: Tracks who created/modified entities and when
- **Soft Delete**: Preserves data history instead of physical deletion
- **Optimistic Concurrency**: Prevents lost updates using `rowversion`

**All entities inherit from BaseEntity**:
```csharp
public class Product : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
}
```

### 2. Domain Abstractions

#### IAuditable
Entities that need audit tracking:
```csharp
public interface IAuditable
{
    DateTime CreatedAtUtc { get; set; }
    string? CreatedBy { get; set; }
    DateTime? ModifiedAtUtc { get; set; }
    string? ModifiedBy { get; set; }
}
```

**Automatically handled by**:
- `SaveChangesInterceptor` in Infrastructure layer
- Populated on entity creation/modification

#### ISoftDeletable
Entities that support soft delete:
```csharp
public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAtUtc { get; set; }
    string? DeletedBy { get; set; }
}
```

**Features**:
- Marks entities as deleted without removing from database
- Preserves data history for auditing
- Automatically filtered in queries via global query filter

#### IHasOwner
Entities owned by a specific user:
```csharp
public interface IHasOwner
{
    Guid OwnerId { get; set; }
    bool IsOwnedBy(Guid userId);
}
```

**Example**:
```csharp
public class Product : BaseEntity, IHasOwner
{
    public Guid OwnerId { get; set; }
    
    public bool IsOwnedBy(Guid userId) => OwnerId == userId;
}
```

**Used for**:
- Authorization (users can only modify their own data)
- Multi-tenancy (data isolation by user)

#### IHasSharedAccess
Entities that can be shared with other users:
```csharp
public interface IHasSharedAccess
{
    ICollection<Guid> SharedWithUserIds { get; set; }
    bool IsSharedWith(Guid userId);
}
```

**Future Use Cases**:
- Collaborative features
- Document sharing
- Team-based access control

### 3. Identity Entities

#### ApplicationUser
Represents an authenticated user:

```csharp
public class ApplicationUser : BaseEntity
{
    // Core Identity
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public bool EmailConfirmed { get; set; }
    public string SecurityStamp { get; set; } = string.Empty;

    // JWT Refresh Token
    public string? RefreshToken { get; set; }
    public DateTime? RefreshTokenExpiryTime { get; set; }

  // Account Lockout
    public int AccessFailedCount { get; set; }
    public bool LockoutEnabled { get; set; }
public DateTime? LockoutEnd { get; set; }

    // Contact Info
    public string? PhoneNumber { get; set; }
    public bool PhoneNumberConfirmed { get; set; }

    // Security
    public bool TwoFactorEnabled { get; set; }

    // Relationships
    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();

    // Business Logic
    public bool IsLockedOut => IsLockedOutAt(DateTime.UtcNow);
    
    public bool IsLockedOutAt(DateTime currentTime)
    {
    return LockoutEnabled && LockoutEnd.HasValue && LockoutEnd.Value > currentTime;
    }
}
```

**Key Features**:
- Custom user entity (not using ASP.NET Core Identity)
- JWT refresh token support
- Account lockout protection
- Email confirmation
- Testable lockout logic (accepts time parameter)

#### ApplicationRole
Represents a user role with permissions:

```csharp
public class ApplicationRole : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
 
    // Comma-separated permission list
    public string Permissions { get; set; } = string.Empty;

    // Relationships
    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();

    // Business Logic
    public bool HasPermission(Permission permission)
    {
        if (string.IsNullOrWhiteSpace(Permissions))
            return false;

        var permissionList = Permissions.Split(',', StringSplitOptions.RemoveEmptyEntries);
        return permissionList.Contains(permission.ToString());
    }

    public void AddPermission(Permission permission)
    {
        var permissions = Permissions.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
        
        if (!permissions.Contains(permission.ToString()))
        {
            permissions.Add(permission.ToString());
     Permissions = string.Join(',', permissions);
        }
    }

    public void RemovePermission(Permission permission)
    {
        var permissions = Permissions.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
  permissions.Remove(permission.ToString());
        Permissions = string.Join(',', permissions);
 }
}
```

**Key Features**:
- Role-based access control (RBAC)
- Permission management
- Built-in permission checking logic
- Efficient comma-separated permission storage

#### UserRole
Many-to-many join entity:

```csharp
public class UserRole : BaseEntity
{
 public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    public Guid RoleId { get; set; }
    public ApplicationRole Role { get; set; } = null!;
}
```

**Purpose**:
- Links users to roles
- Supports many-to-many relationship
- Allows audit tracking of role assignments

#### UserTokens
Stores password reset and email confirmation tokens:

```csharp
public class UserTokens : BaseEntity
{
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    public string? PasswordResetToken { get; set; }
    public DateTime? PasswordResetTokenExpiry { get; set; }

    public string? EmailConfirmationToken { get; set; }
    public DateTime? EmailConfirmationTokenExpiry { get; set; }

    // Business Logic
    public bool IsPasswordResetTokenValid(string token)
    {
   return !string.IsNullOrEmpty(PasswordResetToken)
 && PasswordResetToken == token
        && PasswordResetTokenExpiry.HasValue
            && PasswordResetTokenExpiry.Value > DateTime.UtcNow;
    }

    public bool IsEmailConfirmationTokenValid(string token)
    {
        return !string.IsNullOrEmpty(EmailConfirmationToken)
        && EmailConfirmationToken == token
   && EmailConfirmationTokenExpiry.HasValue
   && EmailConfirmationTokenExpiry.Value > DateTime.UtcNow;
    }
}
```

**Features**:
- Separate token storage for security
- Token expiration support
- Validation logic in domain

### 4. Product Entity

```csharp
public class Product : BaseEntity, IHasOwner
{
    public Product()
    {
        CreatedAtUtc = DateTime.UtcNow;
        CreatedBy = "System";
        OwnerId = Guid.NewGuid();
    }

    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public Guid OwnerId { get; set; }

    public bool IsOwnedBy(Guid userId) => OwnerId == userId;
}
```

**Key Features**:
- Example domain entity for product catalog
- Ownership tracking via `IHasOwner`
- Inherits auditing and soft delete from `BaseEntity`

### 5. Enumerations

#### SystemRole
System-level roles:

```csharp
public enum SystemRole
{
  Guest = 0,
 User = 1,
    Manager = 2,
    Administrator = 3,
    SuperAdmin = 4
}
```

#### Permission
Fine-grained permissions using bitwise flags:

```csharp
[Flags]
public enum Permission
{
    None = 0,

    // Core CRUD (bits 0–3)
    Read   = 1 << 0,   Create = 1 << 1,
    Update = 1 << 2,   Delete = 1 << 3,

    // User/Role Management (bits 4–5)
    ManageUsers = 1 << 4,  ManageRoles = 1 << 5,

    // System & Audit (bits 6–9)
    SystemConfiguration = 1 << 6,
    ViewAuditLogs = 1 << 7,
    ExportData = 1 << 8,  ImportData = 1 << 9,

    // Phase 3 – Payments & Operations (bits 16–19)
    ManagePayments = 1 << 16,  ManageDisbursements = 1 << 17,
    ManageAnalytics = 1 << 18, ManageNotifications = 1 << 19,

    // Phase 5 – Admin Panel (bits 20–24)
    ManageReconciliation     = 1 << 20,
    ViewAdminAuditLog        = 1 << 21,
    ExportAdminAuditLog      = 1 << 22,
    ManageDashboard          = 1 << 23,
    BatchReviewApplications  = 1 << 24
}
```

**Features**:
- Flag-based enumeration (supports combinations)
- Hierarchical organization by feature area
- Phase 5 adds 5 new permissions for reconciliation, audit log, dashboard, and batch review
- Extensible for new permissions

### 6. Constants

#### RoleNames
```csharp
public static class RoleNames
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Administrator = "Administrator";
    public const string Manager = "Manager";
    public const string User = "User";
    public const string Guest = "Guest";
}
```

#### PermissionNames
```csharp
public static class PermissionNames
{
    public const string ViewUsers = "Users.View";
 public const string CreateUsers = "Users.Create";
    public const string EditUsers = "Users.Edit";
    public const string DeleteUsers = "Users.Delete";
    // ... more permissions
}
```

#### RolePermissions
Defines default permissions for each role:

```csharp
public static class RolePermissions
{
    public static class SuperAdmin
    {
        public static Permission GetPermissions() =>
   Permission.ViewUsers | Permission.CreateUsers | Permission.EditUsers |
            Permission.DeleteUsers | Permission.ViewRoles | Permission.CreateRoles |
            Permission.EditRoles | Permission.DeleteRoles | Permission.AssignRoles |
            Permission.ViewProducts | Permission.CreateProducts | 
      Permission.EditProducts | Permission.DeleteProducts |
      Permission.ViewAuditLogs | Permission.SystemConfiguration;
    }

    public static class Administrator
  {
        public static Permission GetPermissions() =>
     Permission.ViewUsers | Permission.CreateUsers | Permission.EditUsers |
            Permission.ViewRoles | Permission.AssignRoles |
   Permission.ViewProducts | Permission.CreateProducts | 
 Permission.EditProducts | Permission.DeleteProducts;
    }

    // ... more roles
}
```

### 7. Value Objects

#### PasswordPolicyOptions
```csharp
public class PasswordPolicyOptions
{
    public int MinimumLength { get; set; } = 8;
    public bool RequireUppercase { get; set; } = true;
    public bool RequireLowercase { get; set; } = true;
    public bool RequireDigit { get; set; } = true;
    public bool RequireSpecialCharacter { get; set; } = true;
    public int MaxFailedAccessAttempts { get; set; } = 5;
    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(15);
}
```

**Used By**:
- Password validation in Application layer
- Account lockout logic

### 8. Domain Extensions

#### PermissionExtensions
```csharp
public static class PermissionExtensions
{
    public static bool HasPermission(this Permission userPermissions, Permission permission)
    {
        return (userPermissions & permission) == permission;
    }

public static Permission AddPermission(this Permission userPermissions, Permission permission)
    {
        return userPermissions | permission;
    }

    public static Permission RemovePermission(this Permission userPermissions, Permission permission)
  {
        return userPermissions & ~permission;
    }

    public static IEnumerable<string> GetPermissionNames(this Permission permissions)
    {
        return Enum.GetValues<Permission>()
   .Where(p => p != Permission.None && permissions.HasPermission(p))
            .Select(p => p.ToString());
    }
}
```

**Usage**:
```csharp
var userPermissions = Permission.ViewProducts | Permission.EditProducts;

// Check permission
if (userPermissions.HasPermission(Permission.ViewProducts))
{
    // User can view products
}

// Add permission
userPermissions = userPermissions.AddPermission(Permission.DeleteProducts);

// Get all permission names
var permissionNames = userPermissions.GetPermissionNames();
// Returns: ["ViewProducts", "EditProducts", "DeleteProducts"]
```

## 📋 Domain Rules & Invariants

### Entity Creation Rules

1. **Always initialize required fields**:
```csharp
public Product()
{
    CreatedAtUtc = DateTime.UtcNow;
    CreatedBy = "System";
    OwnerId = Guid.NewGuid(); // Must be set
}
```

2. **Use default values for safety**:
```csharp
public string Name { get; set; } = string.Empty; // Never null
public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
```

### Business Logic in Entities

✅ **DO** - Put domain logic in entities:
```csharp
public bool IsOwnedBy(Guid userId) => OwnerId == userId;
public bool HasPermission(Permission permission) { /* logic */ }
public bool IsLockedOut => IsLockedOutAt(DateTime.UtcNow);
```

❌ **DON'T** - Put infrastructure concerns in domain:
```csharp
// ❌ NO - Database queries in domain
public async Task<List<Product>> GetUserProducts(Guid userId)
{
  return await _dbContext.Products.Where(p => p.OwnerId == userId).ToListAsync();
}

// ✅ YES - Move to repository in Infrastructure layer
```

### Concurrency Control

All entities inherit `RowVersion` from `BaseEntity`:
```csharp
[Timestamp]
public byte[] RowVersion { get; set; } = Array.Empty<byte>();
```

**How it works**:
1. Entity is loaded with current `RowVersion`
2. Update is attempted with original `RowVersion`
3. Database checks if `RowVersion` matches
4. If changed, throws `DbUpdateConcurrencyException`

**Handled in Application/Infrastructure layers**.

### Soft Delete

Entities are never physically deleted:
```csharp
// ❌ NO - Physical delete
dbContext.Products.Remove(product);

// ✅ YES - Soft delete
product.IsDeleted = true;
product.DeletedAtUtc = DateTime.UtcNow;
product.DeletedBy = currentUser.Email;
```

**Automatically filtered in queries via global query filter**.

## 🧪 Domain Testing

### Entity Tests
```csharp
public class ProductTests
{
    [Fact]
    public void Product_Constructor_InitializesDefaults()
    {
        // Arrange & Act
    var product = new Product();

  // Assert
        Assert.NotEqual(Guid.Empty, product.Id);
        Assert.NotEqual(Guid.Empty, product.OwnerId);
    Assert.NotEqual(default, product.CreatedAtUtc);
  Assert.Equal("System", product.CreatedBy);
    }

    [Fact]
    public void IsOwnedBy_MatchingUserId_ReturnsTrue()
    {
        // Arrange
        var userId = Guid.NewGuid();
     var product = new Product { OwnerId = userId };

     // Act
var result = product.IsOwnedBy(userId);

        // Assert
        Assert.True(result);
    }
}
```

### Business Logic Tests
```csharp
public class ApplicationRoleTests
{
    [Fact]
    public void HasPermission_ExistingPermission_ReturnsTrue()
    {
        // Arrange
  var role = new ApplicationRole 
     { 
            Permissions = "ViewProducts,EditProducts" 
     };

        // Act
        var result = role.HasPermission(Permission.ViewProducts);

    // Assert
      Assert.True(result);
    }

    [Fact]
    public void AddPermission_NewPermission_AddsSuccessfully()
    {
     // Arrange
    var role = new ApplicationRole { Permissions = "ViewProducts" };

        // Act
        role.AddPermission(Permission.EditProducts);

        // Assert
 Assert.Contains("EditProducts", role.Permissions);
    Assert.True(role.HasPermission(Permission.EditProducts));
    }
}
```

### Lockout Logic Tests
```csharp
public class ApplicationUserTests
{
    [Fact]
    public void IsLockedOutAt_ActiveLockout_ReturnsTrue()
    {
        // Arrange
        var user = new ApplicationUser
        {
   LockoutEnabled = true,
       LockoutEnd = DateTime.UtcNow.AddMinutes(10)
   };
        var currentTime = DateTime.UtcNow;

        // Act
        var result = user.IsLockedOutAt(currentTime);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void IsLockedOutAt_ExpiredLockout_ReturnsFalse()
    {
   // Arrange
        var user = new ApplicationUser
        {
   LockoutEnabled = true,
        LockoutEnd = DateTime.UtcNow.AddMinutes(-10)
        };
        var currentTime = DateTime.UtcNow;

        // Act
        var result = user.IsLockedOutAt(currentTime);

 // Assert
      Assert.False(result);
    }
}
```

## 📋 Best Practices

✅ **DO**:
- Keep domain entities framework-independent
- Put business logic in entities
- Use value objects for complex concepts
- Make constructors initialize required fields
- Use domain events for cross-aggregate communication (future)
- Test business logic thoroughly
- Use descriptive property names
- Validate domain invariants in constructors/methods

❌ **DON'T**:
- Add dependencies to other layers
- Put data access logic in entities
- Use database-specific attributes (except `[Timestamp]`)
- Expose collections as mutable (use `IReadOnlyCollection<T>` for read-only)
- Skip initialization in constructors
- Use primitive obsession (wrap in value objects)

## 🔗 Related Documentation

- [Architecture Guide](../../docs/ARCHITECTURE.md) - Clean Architecture overview
- [Application Layer](../VelocityCredit.Application/README.md) - Use cases and CQRS
- [Infrastructure Layer](../VelocityCredit.Infrastructure/README.md) - Persistence
- [Concurrency Guide](../../docs/CONCURRENCY_GUIDE.md) - Optimistic concurrency

## 🤝 Contributing

When adding new domain entities:

1. **Inherit from BaseEntity**: `public class MyEntity : BaseEntity`
2. **Implement domain interfaces**: `IHasOwner`, `IHasSharedAccess`, etc.
3. **Initialize in constructor**: Set required fields
4. **Add business methods**: Put domain logic in the entity
5. **Add to DbContext**: Configure in Infrastructure layer
6. **Write tests**: Test business logic and invariants
7. **Update README**: Document new entities

## 📊 Domain Statistics

| Category | Count | Description |
|----------|-------|-------------|
| **Entities** | 5 | Product, User, Role, UserRole, UserTokens |
| **Abstractions** | 6 | IAuditable, ISoftDeletable, IHasOwner, etc. |
| **Enums** | 2 | SystemRole, Permission |
| **Constants** | 5 | RoleNames, PermissionNames, etc. |
| **Value Objects** | 1 | PasswordPolicyOptions |
| **Extensions** | 1 | PermissionExtensions |
| **Entities** | 5 | Product, User, Role, UserRole, UserTokens |
| **Abstractions** | 6 | IAuditable, ISoftDeletable, IHasOwner, etc. |
| **Enums** | 2 | SystemRole, Permission |
| **Constants** | 5 | RoleNames, PermissionNames, etc. |
| **Value Objects** | 1 | PasswordPolicyOptions |
| **Extensions** | 1 | PermissionExtensions |

> ⚠️ The table above covers the **Identity/Product** domain only. See the Lending section below for the full lending aggregate.

---

## 💳 Lending Domain (Sub-Phase 2B)

The lending aggregate models the full lifecycle of a loan — from borrower onboarding through KYC, loan application, approval, disbursement, EMI repayment, and closure.

### Lending Entities

| Entity | File | Role |
|--------|------|------|
| `Borrower` | `Entities/Lending/Borrower.cs` | Borrower profile + KYC state machine |
| `LoanProduct` | `Entities/Lending/LoanProduct.cs` | Product catalogue with eligibility rules |
| `LoanApplication` | `Entities/Lending/LoanApplication.cs` | Application state machine (Draft → Approved/Rejected) |
| `Loan` | `Entities/Lending/Loan.cs` | Active loan with EMI schedule |
| `Emi` | `Entities/Lending/Emi.cs` | Individual EMI installment state machine |
| `LoanStatusHistory` | `Entities/Lending/LoanStatusHistory.cs` | Immutable audit trail for loan status changes |
| `ApplicationStatusHistory` | `Entities/Lending/ApplicationStatusHistory.cs` | Immutable audit trail for application status changes |

### Lending Enumerations

| Enum | Values | Purpose |
|------|--------|---------|
| `KycStatus` | `Pending, Submitted, Verified, Rejected` | Borrower KYC workflow |
| `ApplicationStatus` | `Draft, Submitted, UnderReview, Approved, Rejected, Cancelled, Expired` | Loan application lifecycle |
| `LoanStatus` | `PendingDisbursement, Active, Closed, DefaultedNPA, WrittenOff` | Active loan lifecycle |
| `EmiStatus` | `Upcoming, Due, Overdue, Paid, PartiallyPaid, Waived` | EMI installment states |
| `LoanProductType` | `Personal, Home, Business, Education, Gold, Vehicle` | Loan categories |
| `LoanClosureType` | `FullPayment, Foreclosure, WriteOff` | How a loan was closed |
| `DocumentType` | `PanCard, Aadhaar, Photo, SalarySlip, BankStatement, ITR, AddressProof, OfferLetter` | KYC document types |
| `EmploymentType` | `Salaried, SelfEmployed, Business, Retired, Student, Unemployed, Other` | Borrower employment categories |
| `Gender` | `Male, Female, Other` | Borrower gender |

### Value Objects

| Value Object | File | Purpose |
|--------------|------|---------|
| `EmiCalculation` | `ValueObjects/EmiCalculation.cs` | Pure decimal EMI formula — `P × r × (1+r)^n / ((1+r)^n - 1)` |

### KYC State Machine (`Borrower`)

```
Pending ──SubmitKyc()──► Submitted ──VerifyKyc(admin)──► Verified
   ▲                         │
   │                    RejectKyc(admin)
   │                         ▼
   └──SubmitKyc()────── Rejected
```

**Key rules:**
- `SubmitKyc()` — allowed from `Pending` OR `Rejected` (resubmission)
- `VerifyKyc(adminUserId)` — only from `Submitted`
- `RejectKyc(adminUserId, reason)` — only from `Submitted`; blank reason throws `ArgumentException`
- `CanApplyForLoan()` — returns `true` only when `KycStatus == Verified`
- `GetAge()` — uses `DateOnly.FromDateTime(DateTime.UtcNow)` internally (no parameter)

### Application State Machine (`LoanApplication`)

```
Draft ──Submit()──► Submitted ──PickUpForReview()──► UnderReview
  │                    │                                  │
Cancel()            Cancel()                    Approve()/Reject()
  │                    │                                  │
  ▼                    ▼                          Approved/Rejected
Cancelled          Cancelled
                                               Approved ──Cancel()──► Cancelled
```

**Key rules:**
- `UpdateStep(stepNumber, json)` — only in `Draft`; step 1 = `PersonalInfoJson`, step 2 = `FinancialInfoJson`
- `Approve(admin, notes, conditions, amount?, tenure?)` — `null` amount/tenure uses requested values; sets `ExpiresAt = UtcNow + 30 days`
- `GetEffectiveStatus()` — returns `Expired` if `Approved` and `ExpiresAt < UtcNow`
- `IsExpired()` — `true` only when `Approved && ExpiresAt < UtcNow`

### Loan Lifecycle (`Loan`)

```
PendingDisbursement ──MarkDisbursed()──► Active ──UpdateOutstandingAfterPayment()──► Closed (auto)
                                           │
                                    ClassifyAsNpa()
                                           │
                                      DefaultedNPA ──WriteOff()──► WrittenOff
```

**Factory method:**
```csharp
var loan = Loan.Create(approvedApplication, loanProduct, "VCL-20260412-00001");
// Calculates EMI, sets DisbursedAmount = principal - processingFee
// Requires application.Status == Approved
```

**EMI schedule:**
```csharp
var emis = loan.GenerateEmiSchedule();
// Reducing-balance; last EMI adjusted for rounding; all start as Upcoming
// Throws if loan already disbursed
```

### EMI State Machine (`Emi`)

```
Upcoming ──MarkAsDue()──► Due ──MarkAsOverdue()──► Overdue
                           │                          │
                      RecordPayment()           RecordPayment()
                           │                          │
                    Paid / PartiallyPaid       Paid / PartiallyPaid

Any (except Paid) ──Waive()──► Waived
```

**Late fee formula:**
```
LateFee = TotalAmount × (annualRate/100/365) × max(0, daysLate - gracePeriod)
```

### Eligibility Check (`LoanProduct.IsEligible`)

```csharp
var (isEligible, reasons) = product.IsEligible(borrower);
// Checks: KYC verified, age range, CIBIL score (if required), monthly income
// Returns all failure reasons — not just the first
```

---

## 🔄 Version History

| Version | Date | Changes |
|---------|------|---------|
| 1.0.0 | 2025-01-24 | Initial domain documentation |
| 1.1.0 | 2026-04-12 | Added Lending aggregate (7 entities, 9 enums, 1 value object) |
| 2.0.0 | 2026-04-14 | Phase 4: AI domain (6 entities, 7 enums, 3 value objects) |

---

## 🤖 AI Domain (Phase 4)

The AI aggregate provides persisted outputs for five ML-driven features — credit scoring, loan recommendations, anomaly detection, financial health assessment, and chatbot conversations.

### AI Entities

| Entity | File | Role |
|--------|------|------|
| `CreditAssessment` | `Entities/AI/CreditAssessment.cs` | AI credit scoring result with derived VelocityScore (300–900) and RiskLevel |
| `LoanRecommendation` | `Entities/AI/LoanRecommendation.cs` | Cached loan product recommendations with 24h expiry |
| `AnomalyAlert` | `Entities/AI/AnomalyAlert.cs` | Spending anomaly alerts with derived severity from anomaly score |
| `FinancialHealthAssessment` | `Entities/AI/FinancialHealthAssessment.cs` | Financial health classification with derived HealthCategory |
| `ChatConversation` | `Entities/AI/ChatConversation.cs` | Chatbot conversation with message limit enforcement |
| `ChatMessage` | `Entities/AI/ChatMessage.cs` | Individual chat message with content length limits (4000 user / 8000 assistant) |

### AI Enumerations

| Enum | Values | Purpose |
|------|--------|---------|
| `RiskLevel` | `Low, Medium, High, VeryHigh` | Credit scoring risk classification |
| `HealthCategory` | `Healthy, AtRisk, Critical` | Financial health classification |
| `AnomalyAlertType` | `SpendingAnomaly, IncomeAnomaly, BalanceAnomaly` | Type of detected anomaly |
| `AlertSeverity` | `Low, Medium, High, Critical` | Anomaly alert severity level |
| `AlertStatus` | `Active, Acknowledged, Dismissed, Resolved` | Alert lifecycle state |
| `ConversationStatus` | `Active, Archived` | Chat conversation state |
| `ChatRole` | `User, Assistant, System` | Message sender role |

### AI Value Objects

| Value Object | File | Purpose |
|--------------|------|---------|
| `CreditScoringFeatures` | `ValueObjects/CreditScoringFeatures.cs` | 14 features for credit scoring model input |
| `TransactionFeatures` | `ValueObjects/TransactionFeatures.cs` | 8 features for anomaly detection model input |
| `FinancialHealthFeatures` | `ValueObjects/FinancialHealthFeatures.cs` | 10 raw features (+ 3 derived by mapper) for financial health model |

### Key Domain Rules

| Rule | Where Enforced |
|------|---------------|
| VelocityScore derived from DefaultProbability: `900 − (prob × 600)` | `CreditAssessment.SetCreditResult()` |
| RiskLevel derived from DefaultProbability thresholds | `CreditAssessment.SetCreditResult()` |
| HealthCategory derived from DefaultProbability thresholds | `FinancialHealthAssessment.SetHealthResult()` |
| AlertSeverity derived from anomaly score thresholds | `AnomalyAlert.SetAnomalyScore()` |
| ChatMessage user content ≤ 4000 chars, assistant ≤ 8000 chars | `ChatMessage.CreateUserMessage()` / `CreateAssistantMessage()` |
| Conversation `CanAcceptMessage()` enforces max message limit | `ChatConversation.CanAcceptMessage()` |
| LoanRecommendation `IsValid()` checks 24h expiry | `LoanRecommendation.IsValid()` |

---

**Maintained by**: Velocity Credit Development Team  
**Last Updated**: 2026-04-14

---

## 🛡️ Admin Domain (Phase 5)

Phase 5 introduces the Admin Panel Enhancement domain — immutable audit trails, reconciliation engine entities, dashboard KPI snapshots, and admin notification preferences.

### Admin Entities

| Entity | File | Base Class | Purpose |
|--------|------|------------|---------|
| `AdminAuditLog` | `Entities/Admin/AdminAuditLog.cs` | `AuditLogEntity` | Immutable, append-only record of every admin action. No soft-delete. |
| `ReconciliationReport` | `Entities/Admin/ReconciliationReport.cs` | `BaseEntity` | Stores results of Razorpay ↔ DB payment matching for a date range |
| `ReconciliationItem` | `Entities/Admin/ReconciliationItem.cs` | `BaseEntity` | Individual payment line item in a reconciliation report |
| `DashboardSnapshot` | `Entities/Admin/DashboardSnapshot.cs` | `BaseEntity` | Pre-computed daily dashboard metrics (one snapshot per date) |
| `AdminNotificationPreference` | `Entities/Admin/AdminNotificationPreference.cs` | `BaseEntity` | Per-admin alert thresholds and notification channel settings |

### Admin Enumerations

| Enum | File | Purpose |
|------|------|---------|
| `AdminAction` | `Enums/AdminAction.cs` | Categorises admin actions for audit trail |
| `ReconciliationReportStatus` | `Enums/ReconciliationReportStatus.cs` | Lifecycle: Pending → InProgress → Completed / Failed |
| `ReconciliationMatchStatus` | `Enums/ReconciliationMatchStatus.cs` | Matched, AmountMismatch, UnmatchedInRazorpay, MissingInRazorpay |
| `ReconciliationResolution` | `Enums/ReconciliationResolution.cs` | Pending, ManuallyVerified, RefundInitiated, Ignored, Escalated |
| `AdminAlertChannel` | `Enums/AdminAlertChannel.cs` | InApp, Email, Both |
| `ChartPeriod` | `Enums/ChartPeriod.cs` | Daily, Weekly, Monthly, Quarterly, Yearly |
| `DashboardChartMetric` | `Enums/DashboardChartMetric.cs` | Chart types: ApplicationFunnel, MonthlyDisbursement, etc. |

### Admin Value Objects

| Value Object | File | Purpose |
|--------------|------|---------|
| `DateRange` | `Common/DateRange.cs` | Inclusive date range with India FY support |
| `ChartDataPoint` | `Common/ChartDataPoint.cs` | Labelled metric value for dashboard charts |

### Enhanced Entities (Phase 5)

| Entity | New Fields / Methods | Purpose |
|--------|---------------------|---------|
| `Payment` | `ReconciliationReportId`, `ReconciledAt`, `ReconciledBy`, updated `SetReconciliation()` | Links payments to reconciliation reports |
| `DisbursementTransfer` | `RetryCount`, `MaxRetries`, `LastRetryAt`, `LastRetryBy`, `RetryReason`, `CanRetry()`, `IncrementRetry()` | Admin-initiated disbursement retries |
| `Notification` | `RetryInitiatedBy`, `RetryReason` | Admin-initiated notification retries |

### Key Domain Rules (Phase 5)

| Rule | Where Enforced |
|------|---------------|
| AdminAuditLog is immutable (no updates, no deletes) | `AdminAuditLog` — private setters, `AuditLogEntity` base class |
| AdminAuditLog sets `CreatedAtUtc` at creation time | `AdminAuditLog.Create()` / `CreateFailure()` factory methods |
| Reconciliation period max 90 inclusive days | `ReconciliationReport.Create()` |
| Amount mismatch tolerance ₹1.00 | `ReconciliationItem.CreateMatched()` |
| Resolved items cannot be re-resolved | `ReconciliationItem.Resolve()` |
| Pending is not a valid resolution outcome | `ReconciliationItem.Resolve()` rejects `ReconciliationResolution.Pending` |
| Resolution notes required for non-ManuallyVerified | `ReconciliationItem.Resolve()` |
| Resolver user ID must not be empty | `ReconciliationItem.Resolve()` validates `resolvedBy` |
| DefaultRate is independent of EMI expected amount | `DashboardSnapshot.UpdateMetrics()` — always uses `metrics.DefaultRate` |
| CollectionEfficiency = 0 when EmiExpected = 0 (no NaN) | `DashboardSnapshot.UpdateMetrics()` |
| DisbursementTransfer retry only when Failed + retries remain | `DisbursementTransfer.CanRetry()` / `IncrementRetry()` |
| NPA/model thresholds must be 0–100% | `AdminNotificationPreference.Update()` |

---

**Last Updated**: 2026-04-15
