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
	builder.Services.AddScoped<ICaptionGenerationService, CaptionGenerationService>();

	// Content Ideas research tools: web research is slow and paid, so results are
	// cached briefly.
	builder.Services.AddMemoryCache();
	builder.Services.AddScoped<IChannelReader, ChannelReader>();
	builder.Services.AddScoped<IContentResearchService, ContentResearchService>();

	// Per-IP request limits for the paid AI endpoints. One AddRateLimiter call:
	// OnRejected is a single setting, so the message is chosen by policy.
	builder.Services.AddRateLimiter(options =>
	{
		options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
		options.OnRejected = async (context, token) =>
		{
			var policy = context.HttpContext.GetEndpoint()?.Metadata
				.GetMetadata<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>()?.PolicyName;
			context.HttpContext.Response.Headers.RetryAfter = "60";
			await context.HttpContext.Response.WriteAsJsonAsync(new
			{
				success = false,
				error = "Too many requests",
				message = policy == "content-research"
					? "You have run several searches in a short time. Please wait a minute and try again."
					: "You have made too many requests. Please wait a minute and try again."
			}, token);
		};

		// Caption generator: each generate call can make up to six AI calls.
		options.AddPolicy(YouTubeCreator.Controllers.CaptionController.GeneratePolicy, context =>
			RateLimitPartition.GetFixedWindowLimiter(
				context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
				_ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
		options.AddPolicy(YouTubeCreator.Controllers.CaptionController.RegeneratePolicy, context =>
			RateLimitPartition.GetFixedWindowLimiter(
				context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
				_ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

		// Content Ideas: a few research runs a minute per visitor.
		options.AddPolicy("content-research", context =>
			RateLimitPartition.GetFixedWindowLimiter(
				context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
				_ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
	});

	// DB
	builder.Services.AddSingleton<DbConnectionFactory>();
	builder.Services.AddScoped<UserRepository>();
	builder.Services.AddScoped<PostRepository>();
	builder.Services.AddScoped<EquipmentRepository>();
	builder.Services.AddScoped<AuthorRepository>();
	builder.Services.AddScoped<ReactionRepository>();
	builder.Services.AddScoped<RedirectRepository>();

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