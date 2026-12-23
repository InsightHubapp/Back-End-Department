using Hangfire;
using InsightHub.Application.Interfaces;
using InsightHub.Domain.Entities;
using InsightHub.Infrastructure;
using InsightHub.Infrastructure.Persistence;
using InsightHub.Infrastructure.Services;
using InsightHub.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Net;
using System.Security.Claims;
using System.Text;

namespace InsightHub
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddInfrastructure(builder.Configuration);

            builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.Password.RequireDigit = true;
                options.Password.RequiredLength = 6;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                // The user name is the email, and these characters are allowed in an email too.
                options.User.AllowedUserNameCharacters += "!#$%&'*/=?^`{|}~";
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

            builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = ApiErrors.FromModelState;
                options.SuppressMapClientErrors = true;
            });

            var jwtKey = builder.Configuration["Jwt:Key"];
            if (string.IsNullOrWhiteSpace(jwtKey))
            {
                throw new InvalidOperationException("Jwt:Key is missing");
            }

            builder.Services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            }).AddJwtBearer(options =>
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
                        Encoding.UTF8.GetBytes(jwtKey))
                };

                // Logout, a password change and account deletion must end tokens that have not expired yet.
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var userId = context.Principal!.FindFirstValue(ClaimTypes.NameIdentifier);
                        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                        var securityStamp = await db.Users
                            .Where(u => u.Id == userId)
                            .Select(u => u.SecurityStamp)
                            .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

                        if (securityStamp == null
                            || context.Principal!.FindFirstValue(TokenStamp.ClaimType) != TokenStamp.Hash(securityStamp))
                        {
                            context.Fail("This session has ended.");
                        }
                    }
                };
            });

            builder.Services.AddCors(options =>
            {
                // Only browsers need this. The mobile app does not.
                options.AddDefaultPolicy(policy =>
                {
                    policy.AllowAnyMethod().AllowAnyHeader();
                    if (builder.Environment.IsDevelopment())
                        policy.AllowAnyOrigin();
                    else
                        policy.WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? []);
                });
            });

            builder.Services.AddRateLimiter(RateLimitPolicies.Register);

            // A proxy on this machine (such as ngrok) is trusted by default. Add the IP of any other proxy to
            // "TrustedProxies", otherwise all users behind it share one rate limit.
            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                foreach (var proxy in builder.Configuration.GetSection("TrustedProxies").Get<string[]>() ?? [])
                {
                    options.KnownProxies.Add(IPAddress.Parse(proxy));
                }
            });

            builder.Services.AddMemoryCache();

            builder.Services.Configure<DataAnalysisSettings>(
                builder.Configuration.GetSection("DataAnalysis"));

            builder.Services.AddHangfire(config =>
                config.UseSqlServerStorage(
                    builder.Configuration.GetConnectionString("DefaultConnection")));
            builder.Services.AddHangfireServer();

            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen(options =>
            {
                options.SwaggerDoc("v1", new OpenApiInfo { Title = "InsightHub API", Version = "v1" });
                
                options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "Enter your JWT token only"
                });

                options.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
                {
                    {
                        new OpenApiSecuritySchemeReference("Bearer", hostDocument: doc, externalResource: null),
                        new List<string>()
                    }
                });
            });

            var app = builder.Build();

            // After Build() so that "dotnet ef" commands do not need a real key.
            if (Encoding.UTF8.GetByteCount(jwtKey) < 32
                || jwtKey.StartsWith("REPLACE", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Jwt:Key is a placeholder or shorter than 32 bytes. Set a long random secret before starting the API.");
            }

            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                SeedData.InitializeAsync(db).GetAwaiter().GetResult();

                if (DummyDataSeeder.IsEnabled(app.Environment.IsDevelopment(), app.Configuration))
                {
                    app.Logger.LogWarning("{Setting} is on: invented employees are added to this database.", DummyDataSeeder.EnabledConfigKey);
                    await DummyDataSeeder.SeedMarketDataAsync(db, userManager);
                }
            }

            app.UseForwardedHeaders();

            app.UseExceptionHandler(errorApp =>
            {
                errorApp.Run(async context =>
                {
                    // UseExceptionHandler has already logged the exception itself.
                    var traceId = context.TraceIdentifier;
                    app.Logger.LogError("The unhandled exception above has trace id {TraceId}", traceId);

                    await context.Response.WriteAsJsonAsync(new
                    {
                        message = "An internal error occurred.",
                        traceId
                    });
                });
            });

            app.UseStatusCodePages(context => ApiErrors.WriteMissingBodyAsync(context.HttpContext));

            if (!app.Environment.IsDevelopment())
            {
                // The redirect only works when the API knows its HTTPS port (ASPNETCORE_HTTPS_PORTS or HTTPS_PORT).
                app.UseHsts();
                app.UseHttpsRedirection();
            }

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
                app.UseHangfireDashboard(options: new DashboardOptions
                {
                    Authorization = new[] { new DirectLocalDashboardFilter() }
                });
            }
         
            app.UseStaticFiles();
            app.UseRouting();
            app.UseCors();

            app.UseAuthentication();
            app.UseRateLimiter();
            app.UseAuthorization();

            app.MapControllers();

            using (var scope = app.Services.CreateScope())
            {
                var recurringJobManager = app.Services.GetRequiredService<IRecurringJobManager>();

                // By class and not by interface, because Hangfire reads the attributes of the registered method.

                recurringJobManager.AddOrUpdate<JobsSyncService>(
                    "job-sync",
                    job => job.RunJobSyncPublic(),
                    Cron.Daily(1)
                );

                recurringJobManager.AddOrUpdate<NewsIngestionService>(
                    "news-ingest",
                    job => job.IngestAsync(),
                    Cron.HourInterval(12)
                );

                recurringJobManager.AddOrUpdate<InterviewQuestionsSyncService>(
                    "interview-questions-sync",
                    job => job.FetchAndStoreQuestions(),
                    Cron.Weekly(DayOfWeek.Saturday, 0)
                );

                // A new database would otherwise stay empty until the first scheduled time, up to a week later.
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var firstSyncs = new (string JobId, Func<Task<bool>> HasData)[]
                {
                    ("job-sync", () => db.JobOffers.AnyAsync()),
                    ("news-ingest", () => db.NewsArticles.AnyAsync()),
                    ("interview-questions-sync", () => db.InterviewQuestions.AnyAsync())
                };

                foreach (var (jobId, hasData) in firstSyncs)
                {
                    try
                    {
                        if (!await hasData())
                        {
                            recurringJobManager.Trigger(jobId);
                        }
                    }
                    catch (Exception ex)
                    {
                        // For example when the migrations have not been applied yet. The rest of the API still works.
                        app.Logger.LogWarning(ex, "Could not check whether {JobId} needs a first sync", jobId);
                    }
                }
            }

            app.Run();
        }
    }
}
