using Internet_1.Data;
using Internet_1.Helpers;
using Internet_1.Hubs;
using Internet_1.Models.Entities;
using Internet_1.Repositories.Abstract;
using Internet_1.Repositories.Concrete;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// =====================================================================
//  KULLANICI GİRİŞ BİLGİLERİ (başlangıç hesapları)
//  Uygulama ilk açıldığında bu hesaplar veritabanında yoksa oluşturulur.
//  Şifreler veritabanına açık metin değil, Identity tarafından hash'lenerek kaydedilir.
// =====================================================================
var seedAccounts = new List<SeedAccount>
{
    //       Ad Soyad            E-posta                          Şifre        Rol
    new("Site Yöneticisi", "admin@anketportali.com",     "Admin123!", UserRoles.Admin),
    new("Mehmet Kaya",     "moderator@anketportali.com", "Mod123!",   UserRoles.Moderator),
    new("Ayşe Yılmaz",     "uye@anketportali.com",       "Uye123!",   UserRoles.User)
};

// MVC
builder.Services.AddControllersWithViews();

// Veritabanı bağlantısı (SQL Server - Code First)
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ---------------------------------------------------------------------
// ASP.NET Identity üyelik sistemi (kullanıcılar + roller)
// ---------------------------------------------------------------------
builder.Services
    .AddIdentity<User, IdentityRole<int>>(options =>
    {
        // Şifre kuralları
        options.Password.RequiredLength = 6;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireNonAlphanumeric = false;

        // Aynı e-posta ile ikinci hesap açılamaz
        options.User.RequireUniqueEmail = true;

        // 5 hatalı girişte hesap 5 dakika kilitlenir
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<TurkishIdentityErrorDescriber>()
    .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>();

// Cookie bazlı oturum ayarları (Identity giriş bilgisini cookie'de tutar)
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.Name = "AnketPortali.Auth";
    options.Cookie.HttpOnly = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// Pasif yapılan ya da rolü değişen kullanıcının oturumu en geç 1 dakikada yenilenir
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.FromMinutes(1));

// Repository katmanı: veritabanındaki her tablo için bir repository
builder.Services.AddScoped<IUserRepository, UserRepository>();                     // AspNetUsers
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();             // Categories
builder.Services.AddScoped<ISurveyRepository, SurveyRepository>();                 // Surveys
builder.Services.AddScoped<IQuestionRepository, QuestionRepository>();             // Questions
builder.Services.AddScoped<IQuestionOptionRepository, QuestionOptionRepository>(); // QuestionOptions
builder.Services.AddScoped<ISurveyResponseRepository, SurveyResponseRepository>(); // SurveyResponses
builder.Services.AddScoped<IAnswerRepository, AnswerRepository>();                 // Answers

// SignalR (yönetim panelinde canlı bildirimler)
builder.Services.AddSignalR();

// AJAX isteklerinde anti-forgery token başlıktan okunur
builder.Services.AddAntiforgery(options => options.HeaderName = "RequestVerificationToken");

var app = builder.Build();

// Migration'ları uygula, rolleri, giriş hesaplarını ve örnek verileri ekle
using (var scope = app.Services.CreateScope())
{
    await DbSeeder.SeedAsync(scope.ServiceProvider, seedAccounts);
}

// Geliştirme ortamında giriş bilgilerini konsola yaz
if (app.Environment.IsDevelopment())
{
    foreach (var account in seedAccounts)
        app.Logger.LogInformation("Giriş bilgisi [{Rol}] {Email} / {Sifre}", account.Role, account.Email, account.Password);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// SignalR hub adresi
app.MapHub<AdminHub>("/hubs/admin");

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
