
using EventSphere.API.Services;
using System.Text;
using EventSphere.API.Data;
using EventSphere.API.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// 1. Database Connection
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    ));

// 2. ASP.NET Core Identity
builder.Services
    .AddIdentity<User, IdentityRole<int>>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// 3. JWT Authentication
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme =
            JwtBearerDefaults.AuthenticationScheme;

        options.DefaultChallengeScheme =
            JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,

            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],

            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(
                    builder.Configuration["Jwt:Key"]!
                )
            )
        };
    });

// 4. Authorization
builder.Services.AddAuthorization();

// 5. CORS - React Frontend
builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactFrontend", policy =>
    {
        policy.WithOrigins("http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// 6. Controllers and OpenAPI
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// 7. Background Service
builder.Services.AddHostedService<EventReminderService>();

// 8. Build Application
var app = builder.Build();

// Seed default roles
using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider
        .GetRequiredService<RoleManager<IdentityRole<int>>>();

    string[] roles =
    {
        RoleConstants.SuperAdmin,
        RoleConstants.EventOrganiser,
        RoleConstants.Participant
    };

    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(
                new IdentityRole<int>(role)
            );
        }
    }

    // Seed local development accounts. Credentials are supplied through User Secrets,
    // never stored in appsettings.json or source control.
    var userManager = scope.ServiceProvider
        .GetRequiredService<UserManager<User>>();

    var demoAccounts = new[]
    {
        new
        {
            ConfigPrefix = "BootstrapAdmin",
            Email = builder.Configuration["BootstrapAdmin:Email"],
            Password = builder.Configuration["BootstrapAdmin:Password"],
            FullName = "EventSphere Super Admin",
            Role = RoleConstants.SuperAdmin
        },
        new
        {
            ConfigPrefix = "BootstrapOrganiser",
            Email = builder.Configuration["BootstrapOrganiser:Email"],
            Password = builder.Configuration["BootstrapOrganiser:Password"],
            FullName = "EventSphere Organiser",
            Role = RoleConstants.EventOrganiser
        },
        new
        {
            ConfigPrefix = "BootstrapParticipant",
            Email = builder.Configuration["BootstrapParticipant:Email"],
            Password = builder.Configuration["BootstrapParticipant:Password"],
            FullName = "EventSphere Participant",
            Role = RoleConstants.Participant
        }
    };

    foreach (var account in demoAccounts)
    {
        if (string.IsNullOrWhiteSpace(account.Email) ||
            string.IsNullOrWhiteSpace(account.Password))
        {
            continue;
        }

        var seededUser = await userManager.FindByEmailAsync(account.Email);

        if (seededUser == null)
        {
            seededUser = new User
            {
                FullName = account.FullName,
                UserName = account.Email,
                Email = account.Email,
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow,
                Role = account.Role
            };

            var createResult = await userManager.CreateAsync(
                seededUser, account.Password);

            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not create {account.ConfigPrefix}: " +
                    string.Join("; ", createResult.Errors.Select(e => e.Description)));
            }
        }

        var currentRoles = await userManager.GetRolesAsync(seededUser);
        if (!currentRoles.Contains(account.Role))
        {
            if (currentRoles.Count > 0)
            {
                var removeResult = await userManager.RemoveFromRolesAsync(
                    seededUser, currentRoles);
                if (!removeResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Could not reset roles for {account.Email}: " +
                        string.Join("; ", removeResult.Errors.Select(e => e.Description)));
                }
            }

            var addResult = await userManager.AddToRoleAsync(
                seededUser, account.Role);
            if (!addResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not assign {account.Role} to {account.Email}: " +
                    string.Join("; ", addResult.Errors.Select(e => e.Description)));
            }
        }

        if (seededUser.Role != account.Role)
        {
            seededUser.Role = account.Role;
            var updateResult = await userManager.UpdateAsync(seededUser);
            if (!updateResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not update role field for {account.Email}: " +
                    string.Join("; ", updateResult.Errors.Select(e => e.Description)));
            }
        }
    }
}

// 9. HTTP Request Pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("ReactFrontend");

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

// 10. Map Controllers
app.MapControllers();

// 11. Health Check
app.MapGet("/health", () =>
    Results.Ok(new { status = "Healthy" })
);

// 12. Run Application
app.Run();
