using System;
using System.Reflection;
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