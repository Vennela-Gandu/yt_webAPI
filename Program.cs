using System;
using System.Reflection;
using System.Threading.RateLimiting;
using YouTubeCreator.Services.ContentResearch;
using YouTubeCreator.Services;

try
{
	var builder = WebApplication.CreateBuilder(args);

	// =========================
	// SERVICES
	// =========================
	builder.Services.AddControllers();
	builder.Services.AddHttpClient();

	builder.Services.AddScoped<IContentGenerationService, ContentGenerationService>();

	// Content Ideas research tools: web research is slow and paid, so results are
	// cached briefly and each visitor is limited to a few runs a minute.
	builder.Services.AddMemoryCache();
	builder.Services.AddScoped<IChannelReader, ChannelReader>();
	builder.Services.AddScoped<IContentResearchService, ContentResearchService>();
	builder.Services.AddRateLimiter(options =>
	{
		options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
		options.AddPolicy("content-research", http =>
			RateLimitPartition.GetFixedWindowLimiter(
				http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
				_ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
		options.OnRejected = async (ctx, token) =>
		{
			ctx.HttpContext.Response.Headers.RetryAfter = "60";
			await ctx.HttpContext.Response.WriteAsJsonAsync(new
			{
				success = false,
				message = "You have run several searches in a short time. Please wait a minute and try again."
			}, token);
		};
	});

	// DB
	builder.Services.AddSingleton<DbConnectionFactory>();
	builder.Services.AddScoped<UserRepository>();
	builder.Services.AddScoped<PostRepository>();
	builder.Services.AddScoped<EquipmentRepository>();
	builder.Services.AddScoped<AuthorRepository>();
	builder.Services.AddScoped<ReactionRepository>();

	// CORS (Allow Angular SSR)
	builder.Services.AddCors(options =>
	{
		options.AddPolicy("AllowFrontend",
			policy =>
			{
				policy.WithOrigins(
					builder.Configuration["WebUIURL"],
					"http://localhost:3000",
					"http://localhost:4200",
					"https://ytcreator.in",
					"https://ssr.ytcreator.in",
					"https://www.ytcreator.in",
					"https://ytcreator.in/",
					"https://ssr.ytcreator.in/",
					"https://www.ytcreator.in/"
					)
					.AllowAnyMethod()
					.AllowAnyHeader()
					.AllowCredentials();
			});
	});

	// Swagger
	builder.Services.AddEndpointsApiExplorer();
	builder.Services.AddSwaggerGen();

	var app = builder.Build();

	// =========================
	// PIPELINE
	// =========================
	if (app.Environment.IsDevelopment())
	{
		app.UseSwagger();
		app.UseSwaggerUI();
	}

	// Serve uploaded images (and other static files) from wwwroot
	app.UseStaticFiles();

	app.UseRouting();

	app.UseCors("AllowFrontend");

	app.UseRateLimiter();

	app.UseAuthorization();

	app.MapControllers();

	app.Run();
}
catch (ReflectionTypeLoadException ex)
{
	Console.WriteLine("ReflectionTypeLoadException occurred!");
	foreach (var loaderEx in ex.LoaderExceptions)
	{
		Console.WriteLine(loaderEx?.Message);
	}
	throw;
}
catch (Exception ex)
{
	Console.WriteLine($"Unexpected error: {ex.Message}");
	throw;
}