using Microsoft.AspNetCore.Http;
using VelocityCredit.Application.Abstractions;

namespace VelocityCredit.Infrastructure.Services;

public class CorrelationIdProvider : ICorrelationIdProvider
{
    private const string CorrelationIdHeader = "X-Correlation-ID";
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CorrelationIdProvider(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid CorrelationId
    {
        get
        {
            var context = _httpContextAccessor.HttpContext;
            if (context is null)
                return Guid.NewGuid();

            // Try to get existing correlation ID from header
            if (context.Request.Headers.TryGetValue(CorrelationIdHeader, out var headerValue)
                && Guid.TryParse(headerValue.ToString(), out var parsed))
            {
                return parsed;
            }

            // Generate and store for this request
            if (!context.Items.TryGetValue(CorrelationIdHeader, out var existing) || existing is not Guid id)
            {
                id = Guid.NewGuid();
                context.Items[CorrelationIdHeader] = id;
            }

            return id;
        }
    }
}
