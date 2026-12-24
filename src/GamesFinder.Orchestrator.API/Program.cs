using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;
using GamesFinder.Orchestrator.Repositories;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Classes;
using GamesFinder.Orchestrator.Domain.Classes.Ingestor;
using GamesFinder.Orchestrator.Domain.Classes.ProfilePictures;
using GamesFinder.Orchestrator.Repositories.Repositories;
using GamesFinder.Orchestrator.Publisher.RabbitMQ;
using GamesFinder.Orchestrator.Domain.Interfaces.Infrastructure;
using GamesFinder.Orchestrator.Publisher.Redis;
using StackExchange.Redis;
using GamesFinder.Orchestrator.Publisher;
using GamesFinder.Orchestrator.Consumers;
using GamesFinder.Orchestrator.Services.DomainServices;
using GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;
using GamesFinder.Orchestrator.Domain.Interfaces.Images;
using GamesFinder.Orchestrator.Services.Images;
using GamesFinder.Orchestrator.Domain.Interfaces.Services.ApplicationServices;
using GamesFinder.Orchestrator.Services.ApplicationServices;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();

builder.Services.AddControllers()
	.AddJsonOptions(options =>
    {
			options.JsonSerializerOptions.Converters.Add(
				new System.Text.Json.Serialization.JsonStringEnumConverter()
			);
	});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddOpenApi();

builder.Services.Configure<MongoDBSettings>(
	builder.Configuration.GetSection("MongoDb"));

builder.Services.AddSingleton<IMongoClient>(sp =>
{
	var settings = sp.GetRequiredService<IOptions<MongoDBSettings>>().Value;
	return new MongoClient(settings.ConnectionString);
});

builder.Services.AddScoped<IMongoDatabase>(sp =>
{
	var settings = sp.GetRequiredService<IOptions<MongoDBSettings>>().Value;
	var client = sp.GetRequiredService<IMongoClient>();
	return client.GetDatabase(settings.Database);
});

// The Identity Server signs access tokens with an RSA private key and publishes the public keys (JWKS)
// through its discovery document. JwtBearer downloads and caches them and refetches them when a token
// carries an unknown "kid", so key rotations on the Identity Server need no change here.
var identityServerUrl = builder.Configuration.GetValue<string>("Security:IdentityServerUrl");
if (!Uri.TryCreate(identityServerUrl, UriKind.Absolute, out var identityServerUri)
		|| (identityServerUri.Scheme != Uri.UriSchemeHttp && identityServerUri.Scheme != Uri.UriSchemeHttps))
	throw new InvalidOperationException("Security:IdentityServerUrl must be an absolute http(s) URL.");

var twp = new TokenValidationParameters
{
	RoleClaimType = ClaimTypes.Role,
	NameClaimType = ClaimTypes.Name,
	ValidateIssuer = true,
	ValidateAudience = true,
	ValidateIssuerSigningKey = true,
	// A single asymmetric algorithm: an HMAC token keyed with the public key bytes must not pass.
	ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 },
	ValidIssuer = builder.Configuration.GetValue<string>("Security:JWTIssuer")
		?? throw new InvalidOperationException("Security:JWTIssuer is not configured."),
	ValidAudience = builder.Configuration.GetValue<string>("Security:JWTAudience")
		?? throw new InvalidOperationException("Security:JWTAudience is not configured."),
	ClockSkew = TimeSpan.FromMinutes(1)
};

var requireJwt = builder.Configuration.GetValue<bool>("Security:RequireJWT");

// Authentication
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
	.AddJwtBearer(options =>
	{
		options.MetadataAddress = new Uri(
			new Uri(identityServerUri.AbsoluteUri.TrimEnd('/') + "/"),
			".well-known/openid-configuration").AbsoluteUri;
		// Plain HTTP is allowed for the Identity Server inside shared-network (http://authserver:8080).
		options.RequireHttpsMetadata = identityServerUri.Scheme == Uri.UriSchemeHttps;
		options.TokenValidationParameters = twp;
	});
builder.Services.AddAuthorization(options =>
{
	if (requireJwt)
    {
			options.FallbackPolicy = new AuthorizationPolicyBuilder()
				.RequireAuthenticatedUser()
				.Build();
    }
});


builder.Services.AddSingleton(new WorkersOptions(
	instantGamingWorkerCount: builder.Configuration.GetValue<int>("Workers:InstantGamingWorkerCount")!,
	instantGamingOverrideBatchSize: builder.Configuration.GetValue<int?>("Workers:InstantGamingOverrideBatchSize"),
	instantGamingMaxBatchSize: builder.Configuration.GetValue<int?>("Workers:InstantGamingMaxBatchSize")
		?? throw new InvalidOperationException("Workers:InstantGamingMaxBatchSize is not configured.")
));

builder.Services.AddMessaging(builder.Configuration);

builder.Services.AddOptions<IngestorTaskLimits>()
	.Bind(builder.Configuration.GetSection(IngestorTaskLimits.SectionName))
	.Validate(limits => limits.AppsPerTask > 0 && limits.AppsPerRequest > 0,
		$"{IngestorTaskLimits.SectionName}:{nameof(IngestorTaskLimits.AppsPerTask)} and {nameof(IngestorTaskLimits.AppsPerRequest)} must be greater than zero.")
	.ValidateOnStart();

builder.Services.AddOptions<ProfilePictureOptions>()
	.Bind(builder.Configuration.GetSection(ProfilePictureOptions.SectionName))
	.Validate(p => p.MaxSizeBytes > 0, "ProfilePicture:MaxSizeBytes must be greater than 0.")
	.Validate(p => p.MinWidth > 0 && p.MinHeight > 0, "ProfilePicture:MinWidth and MinHeight must be greater than 0.")
	.Validate(p => p.MaxWidth >= p.MinWidth && p.MaxHeight >= p.MinHeight,
		"ProfilePicture:MaxWidth and MaxHeight must not be less than MinWidth and MinHeight.")
	.Validate(p => p.AllowedContentTypes.Count > 0, "ProfilePicture:AllowedContentTypes must not be empty.")
	.Validate(p => p.AllowedContentTypes.All(type =>
			ProfilePictureOptions.SupportedContentTypes.Contains(type, StringComparer.OrdinalIgnoreCase)),
		$"Every ProfilePicture:AllowedContentTypes entry must be one of: {string.Join(", ", ProfilePictureOptions.SupportedContentTypes)}.")
	.ValidateOnStart();

builder.Services.AddMemoryCache();
builder.Services.AddSingleton(new CacheOptions(
	tagsMinutes: builder.Configuration.GetValue("Cache:TagsMinutes", 60)
));

builder.Services.AddScoped<IGameRepository, GameRepository>();
builder.Services.AddScoped<IGameOfferRepository, GameOfferRepository>();
builder.Services.AddScoped<IFilteredRepository, FilteredRepository>();
builder.Services.AddScoped<IUserDataRepository, UserDataRepository>();
builder.Services.AddScoped<IProfilePictureRepository, ProfilePictureRepository>();
builder.Services.AddScoped<IUserAccountRepository, UserAccountRepository>();
builder.Services.AddScoped<IUserIntegrationRepository, UserIntegrationRepository>();
builder.Services.AddScoped<IUserWishlistService, UserWishlistService>();
builder.Services.AddScoped<IUserIntegrationService, UserIntegrationService>();
builder.Services.AddScoped<IGameOfferPriceHistoryRepository, GameOfferPriceHistoryRepository>();
builder.Services.AddScoped<IGamesWithOffersService, GamesWithOffersService>();
builder.Services.AddScoped<IScrapeResultsService, ScrapeResultsService>();
builder.Services.AddScoped<IInstantGamingService, InstantGamingService>();
builder.Services.AddScoped<IIngestorStateRepository, IngestorStateRepository>();
builder.Services.AddScoped<IIngestorService, IngestorService>();
builder.Services.AddSingleton<IImageMetadataRemover, ImageMetadataRemover>();
builder.Services.AddScoped<IProfilePictureService, ProfilePictureService>();

builder.Services.AddHostedService<MongoIndexInitializer>();
builder.Services.AddHostedService<InstantGamingWorkersConsumer>();
builder.Services.AddHostedService<IngestorResultsConsumer>();
builder.Services.AddHostedService<IngestorChangesConsumer>();


BsonSerializer.RegisterSerializer(typeof(ECurrency), new EnumSerializer<ECurrency>(BsonType.String));
BsonSerializer.RegisterSerializer(typeof(EVendor), new EnumSerializer<EVendor>(BsonType.String));
BsonSerializer.RegisterSerializer(typeof(EActivationPlatform), new EnumSerializer<EActivationPlatform>(BsonType.String));
BsonSerializer.RegisterSerializer(typeof(EDevice), new EnumSerializer<EDevice>(BsonType.String));
BsonSerializer.RegisterSerializer(typeof(ERegion), new EnumSerializer<ERegion>(BsonType.String));
UserIntegrationRepository.RegisterBsonMappings();

builder.WebHost.ConfigureKestrel(options =>
{
	options.Limits.MinRequestBodyDataRate = null;
});

if (builder.Environment.IsDevelopment())
{
	builder.Services.AddCors(options =>
	{
		options.AddPolicy("DevCors", policy =>
		{
			policy
				.AllowAnyOrigin()
				.AllowAnyHeader()
				.AllowAnyMethod();
		});
	});
}
else
{
	builder.Services.AddCors(options =>
	{
		options.AddPolicy("ProdCors", policy =>
		{
			policy.WithOrigins(builder.Configuration
					.GetSection("Security:CORS:Origins")
					.Get<string[]>() ?? [])
				.AllowAnyMethod()
				.AllowAnyHeader();
		});
	});
}

//TODO: Add userData seeding for default users
var app = builder.Build();

if (builder.Environment.IsDevelopment())
{
	app.MapOpenApi();
	app.Use(async (context, next) =>
	{
		// Enable requests logging
		// Multipart bodies (profile picture uploads) are binary and are not logged; reading them here would also
		// lock the request body size limit before ProfilePictureUploadLimitFilter lowers it.
		if (context.Request.HasFormContentType)
		{
			await next();
			return;
		}

		context.Request.EnableBuffering();
		using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
		var body = await reader.ReadToEndAsync();
		context.Request.Body.Position = 0;

		var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
		logger.LogInformation($"From: {context.Request.Path}/{context.Request.QueryString}\nIncoming Request Body: {body}");
		
		// Accept
		await next();
	});
	app.UseCors("DevCors");
}
else
{
	app.UseCors("ProdCors");
}

app.UseSwagger();
app.UseSwaggerUI();

app.UseAuthentication();
app.UseAuthorization();

app.UseHttpsRedirection();

app.MapControllers();

app.Run();