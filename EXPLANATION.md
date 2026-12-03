# Task Management API: الشرح الكامل

الملف ده مكتوب علشان تقدر ترجع له بعد شهور وتفتكر كل حاجة: المشروع بيعمل إيه، كل ملف ليه موجود، وكل قرار اتاخد ليه. الشرح بالعربي المصري والمصطلحات التقنية بالإنجليزي زي ما بتحب.

> **حالة المشروع:** اتعمل Build كامل بدون Warnings، و **17 Test عدّوا كلهم** على .NET 8، بما فيهم Integration Tests بتشغل الـ API الحقيقي (JWT + Validation + Middleware) على قاعدة بيانات In-Memory. **الشيء الوحيد اللي ماتجربش:** التشغيل على SQL Server حقيقي (مفيش SQL Server عندي). الـ Migration اتولد فعلاً، بس أول تشغيل عندك على SQL Server هو أول اختبار حقيقي ليه.

---

## 1. المشروع بيعمل إيه

API (مفيش شاشات) بيسمح للمستخدم:

- يعمل حساب ويسجل دخول.
- يعمل مهام ويعدلها ويحذفها.
- يحدد أولوية (Low / Medium / High) وموعد انتهاء.
- يتابع الحالة (Todo / InProgress / Done).
- يبحث ويعمل Filter و Sort و Pagination.
- كل مستخدم يشوف مهامه هو بس.

كمان ضفت من عندي: **Refresh Tokens** و **Unit + Integration Tests** (زي ما قلتلك هيفرقوا في المقابلات).

---

## 2. التشغيل خطوة بخطوة

### المتطلبات
- .NET 8 SDK
- SQL Server. على Windows: LocalDB بييجي مع Visual Studio. على أي جهاز: Docker (الأمر في README).

### الخطوات
```bash
cd TaskManager.Api
dotnet user-secrets init
dotnet user-secrets set "Jwt:Key" "اكتب-هنا-سر-طويل-عشوائي-32-حرف-على-الأقل"
dotnet run
```
افتح `http://localhost:5224/swagger`.

لو الـ Connection String مش LocalDB، غيّره في `appsettings.json`.

### إزاي تجرب في Swagger
1. `POST /api/auth/register` بـ Email و FullName و Password (8 حروف على الأقل، حرف كابيتال، رقم).
2. انسخ `accessToken` من الرد.
3. دوس زرار **Authorize** فوق في Swagger والصق الـ Token (من غير كلمة Bearer).
4. جرب `/api/tasks`.

### الاختبارات
```bash
dotnet test
```

---

## 3. هيكل المشروع

```
TaskManager.sln
TaskManager.Api/
  Controllers/     AuthController, TasksController   <- بتستقبل HTTP بس، مفيش منطق
  Services/        AuthService, TaskService, TokenService   <- المنطق كله هنا
  Models/          User, TaskItem, RefreshToken   <- جداول الداتابيز (Entities)
  DTOs/            شكل الـ Request والـ Response
  Data/            AppDbContext (EF Core)
  Validators/      قواعد الـ Validation + Filter بيشغلها
  Middleware/      ExceptionHandlingMiddleware
  Exceptions/      NotFound / Conflict / Unauthorized
  Migrations/      أوامر إنشاء الجداول (اتولدت بـ dotnet ef)
  Program.cs       تجميع كل حاجة (DI + Pipeline)
TaskManager.Tests/
  AuthServiceTests, TaskServiceTests, ApiIntegrationTests
```

**الفكرة الأساسية: Separation of Concerns.** كل طبقة ليها شغلة واحدة:

| الطبقة | شغلتها | ممنوع تعمل |
|---|---|---|
| Controller | تاخد الـ Request وترجع Response | منطق أو Queries |
| Service | قواعد الشغل والتعامل مع DB | تعرف حاجة عن HTTP |
| Entity | شكل الجدول | تتبعت للـ Client مباشرة |
| DTO | شكل الداتا اللي بتدخل وتخرج | تحتوي Password Hash مثلاً |

المشروع Project واحد مقسم Folders، مش Clean Architecture بأربع Projects. ده مقصود: لمشروع بالحجم ده ده الأنسب، وفي المقابلة تقدر تقول "عارف إني ممكن أقسمه لاحقاً لو كبر".

---

## 4. رحلة الـ Request (مهم جداً تفهمها)

مثال: `GET /api/tasks?status=Done`

1. **ExceptionHandlingMiddleware**: بيلف حوالين كل اللي بعده بـ try/catch.
2. **Authentication**: بيقرا الـ JWT من الـ Header ويتأكد من التوقيع والصلاحية.
3. **Authorization**: `[Authorize]` على الـ Controller. من غير Token صالح الرد 401.
4. **ValidationFilter**: بيشغل الـ Validators على الـ Parameters. لو في غلط الرد 400.
5. **Controller**: بيجيب `UserId` من الـ Token وينادي الـ Service.
6. **Service**: بيبني Query على الداتابيز **مفلترة بـ UserId** ويرجع النتيجة.
7. الرد يرجع كـ JSON.

لو حصل Exception في أي خطوة: الـ Middleware بيمسكه ويرجع JSON منظم (ProblemDetails) بالـ Status Code المناسب.

---

## 5. الـ Models والعلاقات

**`Models/User.cs`**

```csharp
namespace TaskManager.Api.Models;

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    // Navigation properties: one user has many tasks and many refresh tokens
    public List<TaskItem> Tasks { get; set; } = new();
    public List<RefreshToken> RefreshTokens { get; set; } = new();
}
```

**`Models/TaskItem.cs`**

```csharp
namespace TaskManager.Api.Models;

public enum TaskItemStatus { Todo = 0, InProgress = 1, Done = 2 }
public enum TaskPriority { Low = 0, Medium = 1, High = 2 }

public class TaskItem
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public TaskItemStatus Status { get; set; } = TaskItemStatus.Todo;
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public DateTime? DueDateUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }

    // Foreign key: every task belongs to exactly one user
    public int UserId { get; set; }
    public User User { get; set; } = null!;
}
```

**`Models/RefreshToken.cs`**

```csharp
namespace TaskManager.Api.Models;

public class RefreshToken
{
    public int Id { get; set; }
    // We store only the SHA-256 hash of the token, never the raw value
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedAtUtc { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public bool IsActive => RevokedAtUtc == null && ExpiresAtUtc > DateTime.UtcNow;
}
```


**النقاط المهمة:**

- **One-to-Many:** User عنده Tasks كتير. في `TaskItem` فيه `UserId` (Foreign Key) و `User` (Navigation Property).
- سميت الكلاس `TaskItem` وليس `Task` علشان `Task` اسم كلاس موجود في .NET (`System.Threading.Tasks.Task`) وهيعمل لخبطة. نفس السبب لـ `TaskItemStatus`.
- التواريخ كلها **UTC** (`DateTime.UtcNow`). دي Best Practice علشان مفيش مشاكل Time Zones.
- `Status` و `Priority` Enums. في الداتابيز بتتخزن **نص** ("Done") علشان تتقري بسهولة.
- `RefreshToken.IsActive` Property محسوبة. مش بتتخزن في DB.

### AppDbContext

**`Data/AppDbContext.cs`**

```csharp
using Microsoft.EntityFrameworkCore;
using TaskManager.Api.Models;

namespace TaskManager.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Email).HasMaxLength(256).IsRequired();
            e.Property(u => u.FullName).HasMaxLength(100).IsRequired();
        });

        b.Entity<TaskItem>(e =>
        {
            e.Property(t => t.Title).HasMaxLength(200).IsRequired();
            e.Property(t => t.Description).HasMaxLength(2000);
            // Store enums as strings so the DB is readable
            e.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(t => t.Priority).HasConversion<string>().HasMaxLength(20);
            e.HasOne(t => t.User).WithMany(u => u.Tasks)
             .HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(t => new { t.UserId, t.Status });
        });

        b.Entity<RefreshToken>(e =>
        {
            e.HasIndex(r => r.TokenHash).IsUnique();
            e.Property(r => r.TokenHash).HasMaxLength(100).IsRequired();
            e.HasOne(r => r.User).WithMany(u => u.RefreshTokens)
             .HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
```


**بيعمل إيه:**

- `HasIndex(u => u.Email).IsUnique()`: يمنع نفس الإيميل مرتين على مستوى الداتابيز نفسها (مش بس في الكود).
- `HasMaxLength`: يحدد حجم الأعمدة بدل `nvarchar(max)`.
- `HasConversion<string>()`: الـ Enum كنص.
- `OnDelete(Cascade)`: لو اتمسح User تتمسح مهامه.
- Index على `(UserId, Status)`: لأن أغلب الـ Queries بتفلتر بيهم.

### Migrations
الـ Migration اتولد بالأمر:
```bash
dotnet ef migrations add InitialCreate --project TaskManager.Api
```
والـ API في وضع Development بيطبقه تلقائي (`Database.Migrate()` في `Program.cs`). لو غيرت Model لاحقاً:
```bash
dotnet ef migrations add اسم_التغيير --project TaskManager.Api
```
(لو `dotnet ef` مش عندك: `dotnet tool install --global dotnet-ef`). في الـ Production مش بنعمل Migrate تلقائي من الكود، بنشغله كخطوة Deploy منفصلة.

---

## 6. الـ DTOs: ليه موجودين؟

**`DTOs/AuthDtos.cs`**

```csharp
namespace TaskManager.Api.DTOs;

public record RegisterRequest(string Email, string FullName, string Password);
public record LoginRequest(string Email, string Password);
public record RefreshRequest(string RefreshToken);
public record AuthResponse(string AccessToken, DateTime AccessTokenExpiresAtUtc, string RefreshToken);
```

**`DTOs/TaskDtos.cs`**

```csharp
using TaskManager.Api.Models;

namespace TaskManager.Api.DTOs;

public record CreateTaskRequest(string Title, string? Description, TaskPriority Priority, DateTime? DueDateUtc);

public record UpdateTaskRequest(string Title, string? Description, TaskItemStatus Status,
                                TaskPriority Priority, DateTime? DueDateUtc);

public record TaskResponse(int Id, string Title, string? Description, TaskItemStatus Status,
                           TaskPriority Priority, DateTime? DueDateUtc, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc);

public class TaskQuery
{
    public TaskItemStatus? Status { get; set; }
    public TaskPriority? Priority { get; set; }
    public string? Search { get; set; }
    // allowed: createdAt, dueDate, priority, title
    public string SortBy { get; set; } = "createdAt";
    public bool Descending { get; set; } = true;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}
```


لو رجعنا الـ Entity مباشرة:

1. هنكشف حقول ماينفعش (زي `PasswordHash`).
2. الـ Client ممكن يبعت `UserId` أو `Id` من عنده (**Over-posting**) ويكتب على بيانات حد تاني.
3. أي تغيير في الجدول يكسر الـ API.

استخدمنا **C# records** لأنها قصيرة و Immutable، وده مناسب جداً للـ DTOs.

`TaskQuery` بيمثل Query String: `?status=Done&search=report&sortBy=dueDate&descending=false&page=2&pageSize=10`.
`PagedResult<T>` بيرجع العناصر مع `totalCount` و `totalPages`.

---

## 7. الـ Authentication

### 7.1 تخزين الـ Password

**`Services/AuthService.cs`**

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TaskManager.Api.Data;
using TaskManager.Api.DTOs;
using TaskManager.Api.Exceptions;
using TaskManager.Api.Models;

namespace TaskManager.Api.Services;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<AuthResponse> LoginAsync(LoginRequest request);
    Task<AuthResponse> RefreshAsync(string refreshToken);
    Task LogoutAsync(string refreshToken);
}

public class AuthService(AppDbContext db, ITokenService tokens, IOptions<JwtSettings> options,
                         ILogger<AuthService> logger) : IAuthService
{
    private readonly JwtSettings _jwt = options.Value;
    private readonly PasswordHasher<User> _hasher = new();

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email))
            throw new ConflictException("This email is already registered.");

        var user = new User { Email = email, FullName = request.FullName.Trim() };
        user.PasswordHash = _hasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        logger.LogInformation("User {UserId} registered", user.Id);
        return await IssueTokensAsync(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);

        // Same message for "no user" and "wrong password" so attackers can't discover which emails exist
        if (user is null ||
            _hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        {
            logger.LogWarning("Failed login attempt");
            throw new UnauthorizedAppException("Invalid email or password.");
        }

        logger.LogInformation("User {UserId} logged in", user.Id);
        return await IssueTokensAsync(user);
    }

    public async Task<AuthResponse> RefreshAsync(string refreshToken)
    {
        var hash = tokens.Hash(refreshToken);
        var stored = await db.RefreshTokens.Include(r => r.User).FirstOrDefaultAsync(r => r.TokenHash == hash);

        if (stored is null || !stored.IsActive)
            throw new UnauthorizedAppException("Invalid or expired refresh token.");

        // Rotation: the old token is revoked and a brand new one is issued
        stored.RevokedAtUtc = DateTime.UtcNow;
        return await IssueTokensAsync(stored.User);
    }

    public async Task LogoutAsync(string refreshToken)
    {
        var hash = tokens.Hash(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(r => r.TokenHash == hash);
        if (stored is { RevokedAtUtc: null })
        {
            stored.RevokedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }
    }

    private async Task<AuthResponse> IssueTokensAsync(User user)
    {
        var (access, expires) = tokens.CreateAccessToken(user);
        var (raw, hash) = tokens.CreateRefreshToken();

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = hash,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_jwt.RefreshTokenDays)
        });
        await db.SaveChangesAsync();

        return new AuthResponse(access, expires, raw);
    }
}
```


- **ماينفعش نخزن الـ Password نفسه.** بنستخدم `PasswordHasher<User>` الجاهز من ASP.NET. بيعمل **Salt عشوائي + PBKDF2 بتكرارات كتير**. ممنوع نكتب Hash بإيدينا (زي MD5 أو SHA بسيط).
- الإيميل بيتحول Lowercase ويتعمله Trim قبل الحفظ والمقارنة.
- رسالة الخطأ في الـ Login **واحدة** سواء الإيميل غلط أو الباسورد غلط: "Invalid email or password". ده علشان المهاجم ماعرفش مين مسجل عندنا (**User Enumeration**).
- كل مرة Login فاشل بيتسجل Warning في الـ Log.

### 7.2 الـ JWT

**`Services/TokenService.cs`**

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TaskManager.Api.Models;

namespace TaskManager.Api.Services;

public interface ITokenService
{
    (string Token, DateTime ExpiresAtUtc) CreateAccessToken(User user);
    (string RawToken, string Hash) CreateRefreshToken();
    string Hash(string rawToken);
}

public class TokenService(IOptions<JwtSettings> options) : ITokenService
{
    private readonly JwtSettings _s = options.Value;

    public (string Token, DateTime ExpiresAtUtc) CreateAccessToken(User user)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_s.Key));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expires = DateTime.UtcNow.AddMinutes(_s.AccessTokenMinutes);

        var jwt = new JwtSecurityToken(_s.Issuer, _s.Audience, claims, expires: expires, signingCredentials: creds);
        return (new JwtSecurityTokenHandler().WriteToken(jwt), expires);
    }

    public (string RawToken, string Hash) CreateRefreshToken()
    {
        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        return (raw, Hash(raw));
    }

    public string Hash(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}
```


الـ JWT عبارة عن 3 أجزاء: Header.Payload.Signature.

- الـ **Payload** فيه الـ Claims (الـ UserId والإيميل والاسم) وده **مش مشفر**، بس **متوقع**. يعني أي حد يقدر يقراه بس مايقدرش يعدل فيه من غير ما التوقيع يبوظ. **متحطش فيه أسرار.**
- بنوقعه بـ `HmacSha256` بالـ Key السرية. الـ Key لازم 32 حرف على الأقل، وتتحط في **user-secrets** أو Environment Variable، مش في Git. (القيمة اللي في `appsettings.json` Placeholder للتجربة بس. الـ Program هيرمي Exception لو أقل من 32 حرف.)
- مدة الـ Access Token **15 دقيقة** بس. لو اتسرق، ضرره محدود.
- الـ `jti` Claim: رقم فريد لكل Token.

### 7.3 الـ Refresh Tokens

المشكلة: Token عمره 15 دقيقة يعني المستخدم يعمل Login كل 15 دقيقة؟ لأ. الحل Refresh Token:

1. الـ Login بيرجع **Access Token** (قصير) و **Refresh Token** (طويل: 7 أيام).
2. لما الـ Access يخلص، الـ Client يبعت الـ Refresh لـ `/api/auth/refresh` ويجيب زوج جديد.

**القرارات اللي في الكود:**

- الـ Refresh Token **قيمة عشوائية** (64 بايت من `RandomNumberGenerator`)، مش JWT.
- في الداتابيز بنخزن **SHA-256 Hash** منه، مش القيمة نفسها. لو الداتابيز اتسربت، التوكنز اللي فيها ماتنفعش (نفس فكرة الباسورد).
- **Rotation:** كل مرة بتستخدم Refresh Token بيتلغي (`RevokedAtUtc`) وبيتعمل واحد جديد. لو حد حاول يستخدم القديم تاني: 401. وده اختبرناه (`Refresh_Rotates_Token_And_Old_One_Stops_Working`).
- `Logout` بيلغي الـ Refresh Token.

**حدود معروفة (قولها في المقابلة بثقة):** لو Refresh Token اتسرق واتستخدم، مفيش حالياً كشف لـ "Reuse" بيلغي كل التوكنز بتاعة المستخدم. ده تطوير ممكن تضيفه.

### 7.4 إعداد الـ JWT في Program.cs

**`Program.cs`**

```csharp
using System.Text;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using TaskManager.Api.Data;
using TaskManager.Api.Middleware;
using TaskManager.Api.Services;
using TaskManager.Api.Validators;

var builder = WebApplication.CreateBuilder(args);

// ---------- Configuration ----------
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection(JwtSettings.SectionName));
var jwt = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
          ?? throw new InvalidOperationException("Missing Jwt configuration section.");
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key must be at least 32 characters.");

// ---------- Database ----------
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ---------- Services (Dependency Injection) ----------
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ITaskService, TaskService>();

// ---------- Validation ----------
builder.Services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>();
builder.Services.AddControllers(o => o.Filters.Add<ValidationFilter>())
    // Accept/return enums as readable text ("High") instead of numbers (2)
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

// ---------- Authentication / Authorization ----------
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });
builder.Services.AddAuthorization();

// ---------- Swagger (with the "Authorize" button for JWT) ----------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Task Manager API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste only the access token. Swagger adds 'Bearer ' for you."
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// ---------- Middleware pipeline (ORDER MATTERS) ----------
app.UseMiddleware<ExceptionHandlingMiddleware>(); // first, so it catches everything below
app.UseSwagger();
app.UseSwaggerUI();
app.UseHttpsRedirection();
app.UseAuthentication(); // who are you?
app.UseAuthorization();  // are you allowed?
app.MapControllers();

// Create / update the database automatically in Development
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

app.Run();
public partial class Program { }
```


أهم الأجزاء:

- `ValidateIssuer / ValidateAudience / ValidateLifetime / ValidateIssuerSigningKey` كلهم `true`: بنتحقق من كل حاجة.
- `ClockSkew = 30 ثانية`: الافتراضي 5 دقايق، وده كتير.
- **ترتيب الـ Middleware مهم:** `UseAuthentication()` قبل `UseAuthorization()`، وقبلهم `ExceptionHandlingMiddleware`.
- `partial class Program` في آخر الملف: علشان الـ Integration Tests تقدر تشغل التطبيق.
- `JsonStringEnumConverter`: علشان الـ Enums تتبعت وتتقري كنص ("High") بدل أرقام.
- **Dependency Injection:** `AddScoped<ITaskService, TaskService>()` يعني نسخة جديدة لكل Request. الـ `DbContext` كمان Scoped.

---

## 8. الـ Tasks Service (قلب المشروع)

**`Services/TaskService.cs`**

```csharp
using Microsoft.EntityFrameworkCore;
using TaskManager.Api.Data;
using TaskManager.Api.DTOs;
using TaskManager.Api.Exceptions;
using TaskManager.Api.Models;

namespace TaskManager.Api.Services;

public interface ITaskService
{
    Task<PagedResult<TaskResponse>> GetAllAsync(int userId, TaskQuery query);
    Task<TaskResponse> GetByIdAsync(int userId, int id);
    Task<TaskResponse> CreateAsync(int userId, CreateTaskRequest request);
    Task<TaskResponse> UpdateAsync(int userId, int id, UpdateTaskRequest request);
    Task DeleteAsync(int userId, int id);
}

public class TaskService(AppDbContext db, ILogger<TaskService> logger) : ITaskService
{
    public async Task<PagedResult<TaskResponse>> GetAllAsync(int userId, TaskQuery q)
    {
        // Authorization: EVERY query starts by filtering on the current user's id
        IQueryable<TaskItem> query = db.Tasks.AsNoTracking().Where(t => t.UserId == userId);

        if (q.Status.HasValue) query = query.Where(t => t.Status == q.Status.Value);
        if (q.Priority.HasValue) query = query.Where(t => t.Priority == q.Priority.Value);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(t => t.Title.Contains(s) || (t.Description != null && t.Description.Contains(s)));
        }

        query = (q.SortBy.ToLowerInvariant(), q.Descending) switch
        {
            ("duedate", true) => query.OrderByDescending(t => t.DueDateUtc),
            ("duedate", false) => query.OrderBy(t => t.DueDateUtc),
            ("priority", true) => query.OrderByDescending(t => t.Priority),
            ("priority", false) => query.OrderBy(t => t.Priority),
            ("title", true) => query.OrderByDescending(t => t.Title),
            ("title", false) => query.OrderBy(t => t.Title),
            (_, true) => query.OrderByDescending(t => t.CreatedAtUtc),
            _ => query.OrderBy(t => t.CreatedAtUtc)
        };

        var total = await query.CountAsync();
        var items = await query
            .Skip((q.Page - 1) * q.PageSize)
            .Take(q.PageSize)
            .Select(t => ToResponse(t))
            .ToListAsync();

        return new PagedResult<TaskResponse>(items, q.Page, q.PageSize, total);
    }

    public async Task<TaskResponse> GetByIdAsync(int userId, int id) =>
        ToResponse(await FindOwnedAsync(userId, id, track: false));

    public async Task<TaskResponse> CreateAsync(int userId, CreateTaskRequest r)
    {
        var task = new TaskItem
        {
            UserId = userId,
            Title = r.Title.Trim(),
            Description = r.Description?.Trim(),
            Priority = r.Priority,
            DueDateUtc = r.DueDateUtc
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        logger.LogInformation("User {UserId} created task {TaskId}", userId, task.Id);
        return ToResponse(task);
    }

    public async Task<TaskResponse> UpdateAsync(int userId, int id, UpdateTaskRequest r)
    {
        var task = await FindOwnedAsync(userId, id, track: true);
        task.Title = r.Title.Trim();
        task.Description = r.Description?.Trim();
        task.Status = r.Status;
        task.Priority = r.Priority;
        task.DueDateUtc = r.DueDateUtc;
        task.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        logger.LogInformation("User {UserId} updated task {TaskId}", userId, id);
        return ToResponse(task);
    }

    public async Task DeleteAsync(int userId, int id)
    {
        var task = await FindOwnedAsync(userId, id, track: true);
        db.Tasks.Remove(task);
        await db.SaveChangesAsync();
        logger.LogInformation("User {UserId} deleted task {TaskId}", userId, id);
    }

    // Returns 404 (not 403) when the task belongs to someone else, so we don't reveal it exists.
    private async Task<TaskItem> FindOwnedAsync(int userId, int id, bool track)
    {
        var query = track ? db.Tasks : db.Tasks.AsNoTracking();
        return await query.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId)
               ?? throw new NotFoundException($"Task {id} was not found.");
    }

    private static TaskResponse ToResponse(TaskItem t) =>
        new(t.Id, t.Title, t.Description, t.Status, t.Priority, t.DueDateUtc, t.CreatedAtUtc, t.UpdatedAtUtc);
}
```


### 8.1 الـ Authorization: كل مستخدم يشوف مهامه بس

ده أهم جزء أمني في المشروع، وفيه **قاعدتين**:

1. الـ `UserId` بييجي من **الـ Token الموقع** (في الـ Controller)، **مش** من الـ URL أو الـ Body. المستخدم مايقدرش يزوره.
2. **كل** Query في الـ Service بتبدأ بـ `Where(t => t.UserId == userId)`. وفي `FindOwnedAsync` بنبحث بـ `Id` **و** `UserId` مع بعض.

لو حد طلب مهمة بتاعة حد تاني بنرجع **404 مش 403**. علشان 403 معناها "المهمة موجودة بس ممنوع" وده بيكشف إنها موجودة. الاختبار `User_Cannot_See_Or_Change_Another_Users_Task` بيثبت ده.

### 8.2 Filtering و Sorting و Pagination

- `IQueryable` بنبنيه **خطوة خطوة**: كل `Where` بيضيف شرط، ولسه ماتنفذش حاجة على الداتابيز.
- التنفيذ الفعلي بيحصل في `CountAsync()` و `ToListAsync()`. ده اسمه **Deferred Execution**.
- ده كله بيتحول لـ SQL واحد: الفلترة والترتيب بتحصل **في SQL Server** مش في الذاكرة.
- **Pagination:** `Skip((page-1)*pageSize).Take(pageSize)`. و `pageSize` أقصاه 50 (Validator بيمنع أكتر).
- الـ Sort بيقبل أسماء محددة بس (`createdAt, dueDate, priority, title`) وبيتحقق منها الـ Validator. ده بيمنع أي حد يحط اسم عمود عشوائي.
- `AsNoTracking()` في القراءة بس: أسرع لأن EF مش لازم يراقب الـ Objects اللي مش هتتعدل.
- **Search:** `Contains` بتتحول لـ `LIKE '%..%'`. كويس لحجم بيانات صغير. لو الداتا كبرت استخدم Full-Text Search.

### 8.3 الـ CRUD

- **Create:** بنبني `TaskItem` من الـ DTO ونحط `UserId` من الـ Token. الـ Status بيبدأ `Todo`.
- **Update (PUT):** بنجيب المهمة (مع `track: true`)، نعدل الحقول، نضبط `UpdatedAtUtc`. الـ `SaveChangesAsync` بيولد UPDATE.
- **Delete:** `Remove` ثم `SaveChanges`.
- كل الـ Methods **async** (`async/await`). ده مش بيخلي الكود أسرع، بس بيخلي الـ Thread يخدم Requests تانية وقت انتظار الداتابيز.

### 8.4 الـ Controller

**`Controllers/TasksController.cs`**

```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.DTOs;
using TaskManager.Api.Services;

namespace TaskManager.Api.Controllers;

[ApiController]
[Authorize] // every endpoint here needs a valid JWT
[Route("api/tasks")]
public class TasksController(ITaskService tasks) : ControllerBase
{
    // The user id comes from the signed token, never from the request body or URL
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<ActionResult<PagedResult<TaskResponse>>> GetAll([FromQuery] TaskQuery query) =>
        Ok(await tasks.GetAllAsync(UserId, query));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TaskResponse>> GetById(int id) =>
        Ok(await tasks.GetByIdAsync(UserId, id));

    [HttpPost]
    public async Task<ActionResult<TaskResponse>> Create(CreateTaskRequest request)
    {
        var created = await tasks.CreateAsync(UserId, request);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TaskResponse>> Update(int id, UpdateTaskRequest request) =>
        Ok(await tasks.UpdateAsync(UserId, id, request));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await tasks.DeleteAsync(UserId, id);
        return NoContent();
    }
}
```


- الـ Controller **رفيع**: بيستقبل ويستدعي Service ويرجع Status Code صح.
- `201 Created` مع `CreatedAtAction` (بيحط Header `Location` فيه رابط المهمة الجديدة)، و `204 NoContent` للحذف.
- `{id:int}` Route Constraint: لو بعت حروف يرجع 404 من غير ما يوصل لكودنا.
- **Primary Constructor** (`TasksController(ITaskService tasks)`): ميزة C# 12 بتوفر كتابة الـ Constructor.

**`Controllers/AuthController.cs`**

```csharp
using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.DTOs;
using TaskManager.Api.Services;

namespace TaskManager.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService auth) : ControllerBase
{
    [HttpPost("register")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Register(RegisterRequest request) =>
        StatusCode(StatusCodes.Status201Created, await auth.RegisterAsync(request));

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request) =>
        Ok(await auth.LoginAsync(request));

    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshRequest request) =>
        Ok(await auth.RefreshAsync(request.RefreshToken));

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshRequest request)
    {
        await auth.LogoutAsync(request.RefreshToken);
        return NoContent();
    }
}
```


---

## 9. الـ Validation

**`Validators/Validators.cs`**

```csharp
using FluentValidation;
using TaskManager.Api.DTOs;

namespace TaskManager.Api.Validators;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(100)
            .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain a digit.");
    }
}

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class RefreshRequestValidator : AbstractValidator<RefreshRequest>
{
    public RefreshRequestValidator() => RuleFor(x => x.RefreshToken).NotEmpty();
}

public class CreateTaskRequestValidator : AbstractValidator<CreateTaskRequest>
{
    public CreateTaskRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.DueDateUtc).GreaterThan(DateTime.UtcNow)
            .When(x => x.DueDateUtc.HasValue)
            .WithMessage("Due date must be in the future.");
    }
}

public class UpdateTaskRequestValidator : AbstractValidator<UpdateTaskRequest>
{
    public UpdateTaskRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
    }
}

public class TaskQueryValidator : AbstractValidator<TaskQuery>
{
    private static readonly string[] Allowed = { "createdAt", "dueDate", "priority", "title" };
    public TaskQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
        RuleFor(x => x.SortBy).Must(s => Allowed.Contains(s, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"SortBy must be one of: {string.Join(", ", Allowed)}");
    }
}
```

**`Validators/ValidationFilter.cs`**

```csharp
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace TaskManager.Api.Validators;

/// Runs the FluentValidation validator (if one exists) for every action argument.
public class ValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var errors = new Dictionary<string, string[]>();

        foreach (var arg in context.ActionArguments.Values)
        {
            if (arg is null) continue;
            var validatorType = typeof(IValidator<>).MakeGenericType(arg.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator) continue;

            var result = await validator.ValidateAsync(new ValidationContext<object>(arg));
            foreach (var g in result.Errors.GroupBy(e => e.PropertyName))
                errors[g.Key] = g.Select(e => e.ErrorMessage).ToArray();
        }

        if (errors.Count > 0)
        {
            context.Result = new BadRequestObjectResult(new ValidationProblemDetails(errors)
            {
                Title = "Validation failed",
                Status = StatusCodes.Status400BadRequest
            });
            return;
        }
        await next();
    }
}
```


- **FluentValidation** بتخلي القواعد مقروءة، وبتفصلها عن الـ DTO.
- `ValidationFilter` بيدور على Validator لكل Parameter في الـ Action تلقائياً، فمش محتاج تكتب `if (!valid)` في كل Controller.
- الرد بيبقى **400** بصيغة `ValidationProblemDetails` وفيه كل الأخطاء مجمعة حسب اسم الحقل.
- تحذير: الـ Validator بتاع Create بيمنع تاريخ ماضي. لكن الـ Update **مش** بيمنعه، علشان المستخدم يقدر يعدل مهمة متأخرة. ده قرار مقصود، غيره لو تحب.
- الـ Validation ده **علشان تجربة المستخدم**. الحماية الحقيقية للداتا بتفضل في الداتابيز (Unique Index و MaxLength).

---

## 10. الـ Global Exception Handling

**`Middleware/ExceptionHandlingMiddleware.cs`**

```csharp
using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.Exceptions;

namespace TaskManager.Api.Middleware;

/// One central place that turns exceptions into clean JSON (ProblemDetails) responses.
public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await next(ctx);
        }
        catch (Exception ex)
        {
            var (status, title) = ex switch
            {
                NotFoundException => (StatusCodes.Status404NotFound, "Not found"),
                ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
                UnauthorizedAppException => (StatusCodes.Status401Unauthorized, "Unauthorized"),
                _ => (StatusCodes.Status500InternalServerError, "Server error")
            };

            if (status == 500)
                logger.LogError(ex, "Unhandled exception on {Method} {Path}", ctx.Request.Method, ctx.Request.Path);
            else
                logger.LogWarning("Handled {Type} on {Method} {Path}: {Message}",
                    ex.GetType().Name, ctx.Request.Method, ctx.Request.Path, ex.Message);

            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = "application/problem+json";
            var problem = new ProblemDetails
            {
                Status = status,
                Title = title,
                // never leak internal exception details for 500
                Detail = status == 500 ? "An unexpected error occurred." : ex.Message,
                Instance = ctx.Request.Path
            };
            await ctx.Response.WriteAsJsonAsync(problem);
        }
    }
}
```

**`Exceptions/AppExceptions.cs`**

```csharp
namespace TaskManager.Api.Exceptions;

public class NotFoundException(string message) : Exception(message);
public class ConflictException(string message) : Exception(message);
public class UnauthorizedAppException(string message) : Exception(message);
```


الفكرة: الـ Service لما يحصل مشكلة بتاعة Business بيرمي Exception بنوع معين (`NotFoundException` مثلاً). والـ Middleware في مكان واحد بيترجمه لـ Status Code:

| Exception | Status |
|---|---|
| NotFoundException | 404 |
| ConflictException | 409 |
| UnauthorizedAppException | 401 |
| أي حاجة تانية | 500 |

- بنستخدم **ProblemDetails**: صيغة قياسية (RFC 7807) للأخطاء في الـ APIs.
- في الـ 500 بنرجع رسالة عامة **"An unexpected error occurred"** ومابنرجعش تفاصيل الـ Exception للـ Client (لأنها بتكشف أسرار الكود). التفاصيل كلها بتتسجل في الـ Log.
- الميزة: الـ Controllers والـ Services مفيهاش `try/catch` متكرر.

---

## 11. الـ Logging

مستخدم `ILogger<T>` الجاهز من ASP.NET، بيتحقن بالـ DI.

- **Information:** أحداث عادية (مستخدم سجل، مهمة اتعملت).
- **Warning:** حاجة غريبة لكن متوقعة (Login فاشل، 404).
- **Error:** مشكلة حقيقية (Exception غير متوقع) مع الـ Stack Trace.
- بنكتب **Structured Logging**: `logger.LogInformation("User {UserId} created task {TaskId}", ...)` وليس String Interpolation. ده بيخلي الأدوات (Seq / Application Insights) تقدر تفلتر بالـ `UserId`.
- **مبنسجلش** Passwords أو Tokens أبداً.
- المستوى متظبط في `appsettings.json`، وقللت ضجيج EF و ASP.NET.
- ده بيطبع على Console. لو عايز ملفات: ضيف **Serilog** (خطوة ممتازة بعد كده).

---

## 12. الاختبارات

**17 Test** في 3 ملفات:

| الملف | بيختبر إيه |
|---|---|
| AuthServiceTests | تسجيل/دخول، إيميل مكرر، باسورد غلط، تخزين Hash، Rotation للـ Refresh، Logout |
| TaskServiceTests | CRUD، عزل المستخدمين، Filter/Search/Sort/Paging، الـ Validators |
| ApiIntegrationTests | الـ API كله بـ HTTP حقيقي: 401 من غير Token، 400 للـ Body الغلط، 409 للإيميل المكرر، دورة كاملة، عزل بين مستخدمين |

الأدوات: **xUnit** و **EF Core InMemory** (كل Test بيعمل داتابيز جديدة) و **WebApplicationFactory** (بيشغل الـ API كله في الذاكرة).

**حدود:** InMemory مش SQL Server، فمش بيطبق Unique Index ولا بيترجم LINQ بنفس طريقة SQL (مثلاً حساسية الحروف في `Contains`). علشان كده أول تشغيل على SQL Server حقيقي مهم. للاحتراف أكتر استخدم **Testcontainers** لتشغيل SQL Server حقيقي في الاختبارات.

---

## 13. مرجع الـ Endpoints

| Method | Route | Auth | الوظيفة |
|---|---|---|---|
| POST | /api/auth/register | لا | إنشاء حساب (201) |
| POST | /api/auth/login | لا | تسجيل دخول |
| POST | /api/auth/refresh | لا | Tokens جديدة |
| POST | /api/auth/logout | لا | إلغاء Refresh Token (204) |
| GET | /api/tasks | نعم | قائمة بفلترة وترتيب وصفحات |
| GET | /api/tasks/{id} | نعم | مهمة واحدة |
| POST | /api/tasks | نعم | إنشاء (201) |
| PUT | /api/tasks/{id} | نعم | تعديل |
| DELETE | /api/tasks/{id} | نعم | حذف (204) |

**أمثلة Body:**

```json
POST /api/auth/register
{ "email": "mo@example.com", "fullName": "Mohamed", "password": "Passw0rdOK" }

POST /api/tasks
{ "title": "Finish report", "description": "Q4", "priority": "High", "dueDateUtc": "2026-12-31T10:00:00Z" }

PUT /api/tasks/1
{ "title": "Finish report", "description": "Q4", "status": "InProgress", "priority": "High", "dueDateUtc": "2026-12-31T10:00:00Z" }
```

**Query أمثلة:**
- `GET /api/tasks?status=Done`
- `GET /api/tasks?priority=High&sortBy=dueDate&descending=false`
- `GET /api/tasks?search=report&page=2&pageSize=5`

---

## 14. أسئلة مقابلة هتتسأل فيها عن المشروع ده

1. **إزاي بتأمن الـ API؟** JWT قصير العمر + Refresh Token بـ Rotation متخزن Hash + Password Hashing بـ PBKDF2 + Authorization على مستوى الـ Query بالـ UserId من الـ Token.
2. **الفرق بين Authentication و Authorization؟** الأولى "أنت مين" (JWT)، التانية "مسموح لك بإيه" (المهمة دي بتاعتك؟).
3. **ليه DTOs؟** منع Over-posting وكشف بيانات حساسة، وفصل شكل الـ API عن الجدول.
4. **الفرق بين Scoped / Transient / Singleton؟** Scoped: نسخة لكل Request (DbContext). Transient: نسخة جديدة كل مرة. Singleton: نسخة واحدة للتطبيق كله.
5. **`IQueryable` vs `IEnumerable`؟** IQueryable بيترجم لـ SQL وبينفذ في الداتابيز. IEnumerable بيشتغل في الذاكرة.
6. **ليه `AsNoTracking`؟** أداء في القراءة.
7. **ليه 404 مش 403؟** علشان ماكشفش إن المورد موجود.
8. **إيه الـ Middleware وترتيبه؟** سلسلة بتعدي عليها الـ Request، والترتيب بيفرق (Authentication قبل Authorization).
9. **إزاي تتعامل مع Concurrency؟** (مش متعمل هنا) تضيف `RowVersion` / `[Timestamp]`.
10. **إيه الـ N+1 Problem؟** (مش موجودة هنا لأننا بنستخدم Projection وبنجيب من جدول واحد.) بتحصل لما تعمل Query لكل عنصر في Loop. الحل `Include` أو Projection.
11. **إيه الفرق بين PUT و PATCH؟** PUT بيستبدل المورد كله، PATCH تعديل جزئي.

---

## 15. تطويرات ممكنة بعد كده (مرتبة بالأفضلية)

1. **Docker + docker-compose** للـ API و SQL Server (ممتاز للـ CV).
2. **GitHub Actions** يشغل `dotnet test` مع كل Push.
3. **Serilog** لـ Logging في ملفات.
4. **Rate Limiting** على `/login` (ASP.NET Core 8 فيه `AddRateLimiter` جاهز).
5. كشف **Refresh Token Reuse**.
6. **Roles** (Admin / User) و `[Authorize(Roles = "Admin")]`.
7. **Testcontainers** للاختبار على SQL Server حقيقي.
8. **Categories / Tags** للمهام (علاقة Many-to-Many، تمرين كويس لـ EF).
9. **Health Checks** و **API Versioning**.
10. **RowVersion** للـ Concurrency.
11. Deploy على Azure / Railway وحط الرابط في الـ CV.

---

## 16. مشاكل ممكن تقابلك

| المشكلة | السبب والحل |
|---|---|
| `Jwt:Key must be at least 32 characters` | ما حطيتش الـ Key. نفذ أمر `dotnet user-secrets set` |
| فشل الاتصال بالداتابيز | الـ Connection String غلط أو SQL Server مش شغال. LocalDB للـ Windows بس، على Mac/Linux استخدم Docker |
| 401 في Swagger | ما دوستش Authorize، أو الـ Token خلص (15 دقيقة). استخدم `/refresh` |
| 400 Validation failed | اقرا حقل `errors` في الرد، فيه السبب بالظبط |
| `dotnet ef` مش معروف | `dotnet tool install --global dotnet-ef --version 8.0.11` |
| Enum بيرجع Error | ابعت النص ("High") مش الرقم، أو الرقم الصحيح (0..2) |

---

## 17. نصيحة أخيرة للـ CV والمقابلة

- ارفع المشروع على GitHub مع الـ README (جاهز) وسكرين شوت من Swagger.
- **افهمه قبل ما تعرضه**: اقرا الملف ده، وشغل المشروع، وغير فيه حاجة بإيدك (ضيف حقل `Category` وMigration جديد مثلاً). اللي بيقدر يعدل في مشروعه هو اللي بيعدي المقابلة.
- في المقابلة قول الحدود اللي ذكرتها بنفسك (الـ Refresh Reuse، InMemory vs SQL، إلخ). ده بيبين إنك فاهم.
