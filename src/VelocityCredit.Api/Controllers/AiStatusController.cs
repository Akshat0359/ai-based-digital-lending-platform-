using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using VelocityCredit.Infrastructure.AI.Security;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Api.Controllers;

/// <summary>
/// Reports the current AI runtime mode so the Blazor UI can render friendly
/// degradation banners (see <c>docs/readiness/06_AI_AND_CONFIGURATION.md §2.2</c>).
/// This endpoint is deliberately unauthenticated because its payload contains
/// only non-sensitive configuration flags (no API keys, no PII) and needs to
/// be reachable from the sign-in screen so the banner appears immediately on
/// login.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/ai/status")]
[ApiVersion("1.0")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class AiStatusController : ControllerBase
{
    private readonly ModelIntegrityCache _modelIntegrityCache;
    private readonly AiOptions _aiOptions;
    private readonly ILogger<AiStatusController> _logger;

    public AiStatusController(
        ModelIntegrityCache modelIntegrityCache,
        IOptions<AiOptions> aiOptions,
        ILogger<AiStatusController> logger)
    {
        _modelIntegrityCache = modelIntegrityCache;
        _aiOptions = aiOptions.Value;
        _logger = logger;
    }

    /// <summary>
    /// Returns a tiny JSON payload the UI polls once on page load to decide
    /// whether to show "chatbot in fallback mode" / "credit scoring offline"
    /// banners.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<AiStatusDto>), StatusCodes.Status200OK)]
    public ActionResult<ApiResponse<AiStatusDto>> GetStatus()
    {
        var onnxReady = CheckOnnxReady();
        var chatbotMode = ResolveChatbotMode();

        var dto = new AiStatusDto
        {
            OnnxModelsReady = onnxReady,
            ChatbotMode = chatbotMode
        };

        return Ok(new ApiResponse<AiStatusDto>
        {
            Success = true,
            Data = dto
        });
    }

    private bool CheckOnnxReady()
    {
        // Delegates to the shared memoised cache so hitting /api/v1/ai/status
        // from multiple pages on every page-load does not trigger an SHA-256
        // rehash of every ONNX file. See ModelIntegrityCache.
        var result = _modelIntegrityCache.GetOrVerify();
        if (!result.IsValid && result.Error is { } ex)
        {
            _logger.LogWarning(ex, "AI status: ONNX model verification failed");
        }
        return result.IsValid;
    }

    private string ResolveChatbotMode()
    {
        var chatbot = _aiOptions.Chatbot;

        if (chatbot.Provider.Equals("Ollama", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(chatbot.OllamaEndpoint))
        {
            return "Ollama";
        }

        var hasOpenAiKey = !string.IsNullOrWhiteSpace(_aiOptions.OpenAI.ApiKey)
                           || !string.IsNullOrWhiteSpace(chatbot.ApiKey);
        return hasOpenAiKey ? "OpenAI" : "FaqFallback";
    }
}
