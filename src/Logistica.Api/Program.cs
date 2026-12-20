using System.Diagnostics;
using System.Threading.RateLimiting;
using Logistica.Api.Controladores;
using Logistica.Api.Errores;
using Logistica.Api.OpenApi;
using Logistica.Application;
using Logistica.Domain.Usuarios;
using Logistica.Infrastructure;
using Logistica.Infrastructure.Seguridad;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// ---------- Composición por capas (hexagonal) ----------
builder.Services.AddAplicacion();
builder.Services.AddInfraestructura(builder.Configuration);

// ---------- Errores: ProblemDetails + IExceptionHandler ----------
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
{
    ctx.ProblemDetails.Instance ??= $"{ctx.HttpContext.Request.Method} {ctx.HttpContext.Request.Path}";
    ctx.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
});
builder.Services.AddExceptionHandler<ManejadorGlobalExcepciones>();

builder.Services.AddControllers();

// ---------- Seguridad: JWT Bearer ----------
var jwt = builder.Configuration.GetSection(OpcionesJwt.Seccion).Get<OpcionesJwt>()
          ?? throw new InvalidOperationException("Falta la sección 'Jwt' en la configuración.");
if (jwt.Clave.Length < 32)
    throw new InvalidOperationException(
        "Jwt:Clave debe tener al menos 32 caracteres. Configúrela con user-secrets o la variable de entorno Jwt__Clave.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // conservar los nombres cortos (sub, unique_name, role)
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Emisor,
            ValidateAudience = true,
            ValidAudience = jwt.Audiencia,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwt.LlaveFirma(),
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromSeconds(30), // por defecto son 5 min; se reduce para respetar la expiración
            NameClaimType = ClaimsLogistica.Usuario,
            RoleClaimType = ClaimsLogistica.Rol
        };
        o.Events = new JwtBearerEvents
        {
            // 401 y 403 también salen como ProblemDetails, igual que el resto de errores.
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                var expirado = ctx.AuthenticateFailure is SecurityTokenExpiredException;
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                ctx.Response.Headers.WWWAuthenticate = expirado
                    ? "Bearer error=\"invalid_token\", error_description=\"The token expired\""
                    : "Bearer";
                await EscribirProblema(ctx.HttpContext, StatusCodes.Status401Unauthorized, "No autorizado",
                    expirado ? "TOKEN_EXPIRADO" : "NO_AUTENTICADO",
                    expirado ? "La sesión expiró. Inicie sesión nuevamente." : "Se requiere un token JWT válido.");
            },
            OnForbidden = ctx => EscribirProblema(ctx.HttpContext, StatusCodes.Status403Forbidden, "Acceso denegado",
                "SIN_PERMISO", "Su rol no tiene permiso para este recurso.")
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Politicas.Reportes, p => p.RequireRole(Roles.Coordinador))
    // Seguro por defecto: todo endpoint nuevo exige autenticación aunque olviden el [Authorize].
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// Mitiga fuerza bruta sobre el login: 10 intentos por minuto por IP.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(Politicas.LimiteLogin, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "anonimo",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

// ---------- CORS para el frontend Angular ----------
var origenes = builder.Configuration.GetSection("Cors:OrigenesPermitidos").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origenes).AllowAnyHeader().AllowAnyMethod()));

// ---------- OpenAPI + Swagger UI con Bearer ----------
builder.Services.AddOpenApi(o => o.AddDocumentTransformer<TransformadorSeguridadBearer>());
builder.Services.AddHealthChecks();

// Detrás de un balanceador (ALB en AWS) el TLS termina en el balanceador: se confía en X-Forwarded-*
// para conocer el esquema real (https) y la IP del cliente. Sin esto, UseHttpsRedirection entra en bucle.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear(); // el ALB no tiene IP fija; el contenedor solo es alcanzable desde él
    o.KnownProxies.Clear();
});

// Swagger: siempre en Development; en otros ambientes solo si se habilita explícitamente (Swagger__Habilitado=true).
var swaggerHabilitado = builder.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Swagger:Habilitado");

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages(); // 404 de ruta, 405, etc. también como ProblemDetails

if (swaggerHabilitado)
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "Logística API v1");
        o.RoutePrefix = "swagger";
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    // /health queda fuera: el health check del balanceador llega por HTTP interno y debe responder 200.
    app.UseWhen(ctx => !ctx.Request.Path.StartsWithSegments("/health"), rama => rama.UseHttpsRedirection());
}

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

await app.Services.InicializarBaseDatosAsync();
await app.RunAsync();

static Task EscribirProblema(HttpContext http, int status, string titulo, string codigo, string detalle)
{
    http.Response.StatusCode = status;
    var problema = new ProblemDetails { Status = status, Title = titulo, Detail = detalle, Type = $"https://httpstatuses.io/{status}" };
    problema.Extensions["codigo"] = codigo;
    return http.RequestServices.GetRequiredService<IProblemDetailsService>()
        .WriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = problema }).AsTask();
}

/// <summary>Expuesto para pruebas de integración con WebApplicationFactory.</summary>
public partial class Program;
