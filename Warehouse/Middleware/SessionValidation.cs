using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Caching.Memory;

namespace Warehouse.Middleware
{
    // Control de sesión única: valida contra el microservicio Security que el sid del JWT
    // sigue siendo la sesión activa del usuario (otro login la pudo haber reemplazado).
    public static class SessionValidation
    {
        private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(45);

        public static Task OnTokenValidated(TokenValidatedContext context)
        {
            var sid = context.Principal?.FindFirst("sid")?.Value;
            var userId = context.Principal?.FindFirst("nameid")?.Value
                ?? context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(sid) || string.IsNullOrEmpty(userId)) return Task.CompletedTask;

            var cache = context.HttpContext.RequestServices.GetRequiredService<IMemoryCache>();
            var cacheKey = $"session-valid:{userId}:{sid}";

            if (cache.TryGetValue(cacheKey, out bool cachedValid))
            {
                if (!cachedValid) context.Fail("SESSION_REPLACED");
                return Task.CompletedTask;
            }

            return ValidateAsync(context, cache, cacheKey, userId, sid);
        }

        private static async Task ValidateAsync(TokenValidatedContext context, IMemoryCache cache, string cacheKey, string userId, string sid)
        {
            try
            {
                var config = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
                var baseUrl = config["SecurityApi:BaseUrl"];
                if (string.IsNullOrEmpty(baseUrl)) return;

                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
                var response = await client.GetAsync($"{baseUrl}/Auth/session-check/{userId}/{sid}");

                var valid = true;
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    valid = doc.RootElement.TryGetProperty("valid", out var v) && v.GetBoolean();
                }

                cache.Set(cacheKey, valid, CacheTtl);
                if (!valid) context.Fail("SESSION_REPLACED");
            }
            catch
            {
            }
        }

        // context.Fail() por sí solo devuelve un 401 sin cuerpo; el frontend necesita el mensaje
        // explícito para distinguir "sesión reemplazada" de cualquier otro 401 y forzar el logout.
        public static Task OnChallenge(JwtBearerChallengeContext context)
        {
            if (context.AuthenticateFailure?.Message != "SESSION_REPLACED") return Task.CompletedTask;

            context.HandleResponse();
            context.Response.StatusCode = 401;
            context.Response.ContentType = "application/json";
            return context.Response.WriteAsync(JsonSerializer.Serialize(new { message = "SESSION_REPLACED" }));
        }
    }
}
