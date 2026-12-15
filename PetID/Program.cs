using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using PetID.Data;
using System.Net;
using PetID.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto |
        ForwardedHeaders.XForwardedHost;
    options.ForwardLimit = 1;
    options.KnownProxies.Add(IPAddress.Loopback);
    options.KnownProxies.Add(IPAddress.IPv6Loopback);
});
builder.Services.AddDbContext<PetIdDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("PetID")
        ?? throw new InvalidOperationException("No se configuró la conexión SQL PetID.")));
builder.Services.AddScoped<IPasswordHasher<PetUser>, PasswordHasher<PetUser>>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Home/Login";
        options.AccessDeniedPath = "/Home/Login";
    });

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<PetIdDbContext>();
    await dbContext.Database.EnsureCreatedAsync();
    await EnsurePetIdSchemaAsync(dbContext);

    if (app.Environment.IsDevelopment() && !await dbContext.Users.AnyAsync())
    {
        var user = new PetUser
        {
            Email = "admin@petid.com",
            NormalizedEmail = "ADMIN@PETID.COM"
        };
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<PetUser>>();
        user.PasswordHash = passwordHasher.HashPassword(user, "admin123");
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
    }
}

// Apply Dev Tunnels' forwarded public host and HTTPS scheme before redirects and URL generation.
app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
// Serve static files from wwwroot (images, css, js)
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();

static async Task EnsurePetIdSchemaAsync(PetIdDbContext dbContext)
{
    await dbContext.Database.ExecuteSqlRawAsync(
        "IF OBJECT_ID(N'dbo.Pets', N'U') IS NULL BEGIN " +
        "CREATE TABLE dbo.Pets (Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Pets PRIMARY KEY, OwnerId int NOT NULL, " +
        "Name nvarchar(100) NOT NULL, Species nvarchar(50) NOT NULL, Breed nvarchar(100) NULL, Description nvarchar(1000) NULL, " +
        "PhotoPath nvarchar(500) NULL, PublicContact nvarchar(254) NULL, IsLost bit NOT NULL CONSTRAINT DF_Pets_IsLost DEFAULT 0, " +
        "CreatedAt datetime2 NOT NULL CONSTRAINT DF_Pets_CreatedAt DEFAULT SYSUTCDATETIME(), " +
        "CONSTRAINT AK_Pets_Id_OwnerId UNIQUE (Id, OwnerId), " +
        "CONSTRAINT FK_Pets_Users_OwnerId FOREIGN KEY (OwnerId) REFERENCES dbo.Users(Id) ON DELETE CASCADE); " +
        "CREATE INDEX IX_Pets_OwnerId ON dbo.Pets(OwnerId); END; " +
        "IF COL_LENGTH(N'dbo.Pets', N'PhotoPath') IS NULL ALTER TABLE dbo.Pets ADD PhotoPath nvarchar(500) NULL; " +
        "IF COL_LENGTH(N'dbo.Pets', N'PublicContact') IS NULL ALTER TABLE dbo.Pets ADD PublicContact nvarchar(254) NULL; " +
        "IF COL_LENGTH(N'dbo.Pets', N'IsLost') IS NULL ALTER TABLE dbo.Pets ADD IsLost bit NOT NULL CONSTRAINT DF_Pets_IsLost_Upgrade DEFAULT 0 WITH VALUES; " +
        "IF OBJECT_ID(N'dbo.NfcIdentifiers', N'U') IS NULL BEGIN " +
        "CREATE TABLE dbo.NfcIdentifiers (Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_NfcIdentifiers PRIMARY KEY, " +
        "OwnerId int NOT NULL, PetId int NULL, PublicId uniqueidentifier NOT NULL CONSTRAINT DF_NfcIdentifiers_PublicId DEFAULT NEWID(), " +
        "NfcUid nvarchar(128) NULL, IsActive bit NOT NULL CONSTRAINT DF_NfcIdentifiers_IsActive DEFAULT 1, " +
        "CreatedAt datetime2 NOT NULL CONSTRAINT DF_NfcIdentifiers_CreatedAt DEFAULT SYSUTCDATETIME(), " +
        "CONSTRAINT FK_NfcIdentifiers_Users_OwnerId FOREIGN KEY (OwnerId) REFERENCES dbo.Users(Id) ON DELETE CASCADE, " +
        "CONSTRAINT FK_NfcIdentifiers_Pets_PetId_OwnerId FOREIGN KEY (PetId, OwnerId) REFERENCES dbo.Pets(Id, OwnerId) ON DELETE NO ACTION); " +
        "CREATE UNIQUE INDEX IX_NfcIdentifiers_PublicId ON dbo.NfcIdentifiers(PublicId); " +
        "CREATE INDEX IX_NfcIdentifiers_OwnerId ON dbo.NfcIdentifiers(OwnerId); END; " +
        "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_NfcIdentifiers_NfcUid' AND object_id = OBJECT_ID(N'dbo.NfcIdentifiers')) " +
        "CREATE UNIQUE INDEX IX_NfcIdentifiers_NfcUid ON dbo.NfcIdentifiers(NfcUid) WHERE NfcUid IS NOT NULL; " +
        "IF OBJECT_ID(N'dbo.NfcScanEvents', N'U') IS NULL BEGIN " +
        "CREATE TABLE dbo.NfcScanEvents (Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_NfcScanEvents PRIMARY KEY, " +
        "NfcIdentifierId int NOT NULL, ScannedAt datetime2 NOT NULL CONSTRAINT DF_NfcScanEvents_ScannedAt DEFAULT SYSUTCDATETIME(), " +
        "CONSTRAINT FK_NfcScanEvents_NfcIdentifiers_NfcIdentifierId FOREIGN KEY (NfcIdentifierId) " +
        "REFERENCES dbo.NfcIdentifiers(Id) ON DELETE CASCADE); " +
        "CREATE INDEX IX_NfcScanEvents_NfcIdentifierId_ScannedAt ON dbo.NfcScanEvents(NfcIdentifierId, ScannedAt); END;");
}
