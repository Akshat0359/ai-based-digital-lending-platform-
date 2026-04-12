# Phase 4.3 — AI Chatbot

> **Last Updated:** 12 April 2026  
> **Objective:** Conversational assistant for loan inquiries, eligibility checks, and FAQ  
> **Stack:** Microsoft Semantic Kernel 1.74.0 + OpenAI GPT-5.4-nano  
> **Architecture:** Function calling + in-memory RAG (no vector DB for prototype)

---

## 1. LLM Provider Selection

### Cost Comparison (as of 12 April 2026)

| Provider/Model | Input (per 1M tokens) | Output (per 1M tokens) | Context Window | Function Calling | Free Tier |
|---------------|----------------------|------------------------|---------------|-----------------|-----------|
| **OpenAI GPT-5.4-nano** | **$0.20** | **$1.25** | **272K–400K** | ✅ Full | ❌ |
| OpenAI GPT-5.4-mini | $2.50 | $10.00 | 1M | ✅ Full | ❌ |
| OpenAI GPT-5.4 | $2.50 | $15.00 | 1M | ✅ Full | ❌ |
| Groq Llama 4 Scout | $0.11 | $0.34 | 128K | ✅ (limited) | ✅ |
| Groq Llama 3.3 70B | $0.59 | $0.79 | 128K | ✅ (limited) | ✅ |
| Groq Llama 3.1 8B | $0.05 | $0.08 | 128K | ✅ (basic) | ✅ |
| Ollama (local) | $0 (infra) | $0 (infra) | Model-dep | ✅ | ✅ (self-hosted) |

### Recommendation: GPT-5.4-nano (Production) + Ollama (Development)

**GPT-5.4-nano for production:**
- Best cost-to-quality ratio for a lending chatbot
- 272K–400K context window fits entire FAQ + conversation history + loan product catalog
- Full function calling support — critical for Semantic Kernel plugins
- Streaming and tool use supported
- No fine-tuning needed (use system prompt + function calling)
- **Cost estimate:** ~100K conversations/month × ~2K tokens each = 200M tokens → ~$40 input + $250 output = **~$290/month**

**Ollama for development:**
- No API cost, no network dependency
- Use `llama3.1:8b` or `phi-4` locally for testing
- Semantic Kernel supports Ollama via `Microsoft.SemanticKernel.Connectors.Ollama`
- Test function calling behavior before deploying to production

**Groq as fallback:**
- Free tier (no credit card) with Llama 4 Scout at 1,000 req/day
- Rate limits: ~30K tokens/min for Scout, ~6K tokens/min for Llama 3.3 70B
- Good for staging/demo environments
- Function calling support is improving but not as reliable as OpenAI

---

## 2. Semantic Kernel Integration

### NuGet Packages (add to `Directory.Packages.props`)

```xml
<!-- AI / Semantic Kernel -->
<PackageVersion Include="Microsoft.SemanticKernel" Version="1.74.0" />
<PackageVersion Include="Microsoft.SemanticKernel.Connectors.OpenAI" Version="1.74.0" />
```

### Kernel Setup

```csharp
// src/VelocityCredit.Infrastructure/AI/ChatbotServiceFactory.cs
public static class ChatbotServiceFactory
{
    public static Kernel CreateKernel(IConfiguration configuration, IMediator mediator)
    {
        var builder = Kernel.CreateBuilder();

        // OpenAI GPT-5.4-nano
        builder.AddOpenAIChatCompletion(
            modelId: "gpt-5.4-nano",
            apiKey: configuration["OpenAI:ApiKey"]!
        );

        var kernel = builder.Build();

        // Register function-calling plugins
        kernel.Plugins.Add(
            kernel.CreatePluginFromObject(new LoanProductPlugin(mediator)));
        kernel.Plugins.Add(
            kernel.CreatePluginFromObject(new EligibilityPlugin(mediator)));
        kernel.Plugins.Add(
            kernel.CreatePluginFromObject(new FaqPlugin()));
        kernel.Plugins.Add(
            kernel.CreatePluginFromObject(new EmiCalculatorPlugin()));

        return kernel;
    }
}
```

---

## 3. Function Calling Plugins

### Plugin 1: Loan Product Information

```csharp
public class LoanProductPlugin
{
    private readonly IMediator _mediator;

    public LoanProductPlugin(IMediator mediator) => _mediator = mediator;

    [KernelFunction, Description("Get available loan products with their terms, interest rates, and eligibility criteria")]
    public async Task<string> GetLoanProducts(
        [Description("Optional filter: personal, business, education, or emergency")]
        string? loanType = null)
    {
        // Calls existing GetLoanProductsQuery via MediatR
        var query = new GetLoanProductsQuery { Type = loanType };
        var result = await _mediator.Send(query);
        return JsonSerializer.Serialize(result.Value, new JsonSerializerOptions { WriteIndented = true });
    }

    [KernelFunction, Description("Get details about a specific loan product by its code")]
    public async Task<string> GetLoanProductDetails(
        [Description("Product code: PERSONAL, BUSINESS, EDUCATION, or EMERGENCY")]
        string productCode)
    {
        // Calls existing query
        var query = new GetLoanProductByCodeQuery { Code = productCode };
        var result = await _mediator.Send(query);
        return result.IsSuccess
            ? JsonSerializer.Serialize(result.Value)
            : $"Product '{productCode}' not found.";
    }
}
```

### Plugin 2: Eligibility Check

```csharp
public class EligibilityPlugin
{
    private readonly IMediator _mediator;

    public EligibilityPlugin(IMediator mediator) => _mediator = mediator;

    [KernelFunction, Description("Check if a borrower is eligible for a specific loan product")]
    public async Task<string> CheckEligibility(
        [Description("The borrower's ID (GUID)")] string borrowerId,
        [Description("The loan product code")] string productCode,
        [Description("Requested loan amount in INR")] decimal loanAmount,
        [Description("Requested tenure in months")] int tenureMonths)
    {
        // Calls existing CheckProductEligibilityQuery
        var query = new CheckProductEligibilityQuery
        {
            BorrowerId = Guid.Parse(borrowerId),
            ProductCode = productCode,
            RequestedAmount = loanAmount,
            RequestedTenure = tenureMonths
        };
        var result = await _mediator.Send(query);
        return JsonSerializer.Serialize(result.Value);
    }
}
```

### Plugin 3: FAQ (In-Memory RAG)

```csharp
public class FaqPlugin
{
    // In-memory FAQ store — no vector DB needed for prototype
    private static readonly Dictionary<string, string> FaqData = new()
    {
        ["What documents are required for a personal loan?"] =
            "For a personal loan, you need: PAN card, Aadhaar card, last 3 months salary slips, " +
            "bank statement (6 months), address proof, and passport-size photographs.",

        ["What is the minimum CIBIL score required?"] =
            "The minimum CIBIL score varies by product: Personal Loan requires 650+, " +
            "Business Loan requires 700+, Education Loan requires 600+, Emergency Loan requires 550+.",

        ["How long does loan approval take?"] =
            "Loan applications are typically reviewed within 2-3 business days. " +
            "Once approved, disbursement happens within 24-48 hours.",

        ["What is the interest rate for a personal loan?"] =
            "Personal loan interest rates range from 10% to 24% per annum, " +
            "depending on your CIBIL score, income, and employment type.",

        ["Can I prepay my loan?"] =
            "Yes, prepayment is allowed. Some products may have a prepayment penalty " +
            "(typically 0-2% of outstanding amount). Check your loan terms for details.",

        ["What is DTI ratio?"] =
            "DTI (Debt-to-Income) ratio is calculated as (total monthly EMIs / monthly income). " +
            "Most products require DTI below 0.5 (50%).",

        ["How is EMI calculated?"] =
            "EMI = [P × r × (1+r)^n] / [(1+r)^n - 1], where P = principal, " +
            "r = monthly interest rate (annual rate / 12 / 100), n = tenure in months.",

        ["What happens if I miss an EMI payment?"] =
            "Missing an EMI payment may result in a late fee (2% p.a. on overdue amount), " +
            "negative impact on your CIBIL score, and potential loan recall after 3 missed payments.",

        // Add 50+ more FAQ entries covering all loan products...
    };

    [KernelFunction, Description("Search the FAQ knowledge base for answers to common questions about loans")]
    public string SearchFaq(
        [Description("The user's question about loans, eligibility, documents, or processes")]
        string question)
    {
        // Simple keyword matching for prototype
        // For production, use embeddings + cosine similarity
        var bestMatch = FaqData
            .OrderByDescending(kvp => ComputeKeywordOverlap(question, kvp.Key))
            .FirstOrDefault();

        return bestMatch.Value ?? "I don't have a specific answer for that. " +
            "Please contact our support team at support@velocitycredit.com.";
    }

    private static double ComputeKeywordOverlap(string query, string key)
    {
        var queryWords = query.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var keyWords = key.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return queryWords.Intersect(keyWords).Count() / (double)Math.Max(queryWords.Length, 1);
    }
}
```

### Plugin 4: EMI Calculator

```csharp
public class EmiCalculatorPlugin
{
    [KernelFunction, Description("Calculate the monthly EMI for a given loan amount, interest rate, and tenure")]
    public string CalculateEmi(
        [Description("Loan amount in INR")] decimal principal,
        [Description("Annual interest rate as percentage (e.g., 12.5)")] decimal annualRate,
        [Description("Loan tenure in months")] int tenureMonths)
    {
        if (principal <= 0 || annualRate <= 0 || tenureMonths <= 0)
            return "Invalid input. All values must be positive.";

        var monthlyRate = annualRate / 12 / 100;
        var emi = principal * monthlyRate *
            (decimal)Math.Pow((double)(1 + monthlyRate), tenureMonths) /
            ((decimal)Math.Pow((double)(1 + monthlyRate), tenureMonths) - 1);

        var totalPayable = emi * tenureMonths;
        var totalInterest = totalPayable - principal;

        return $"Monthly EMI: ₹{emi:N0}\n" +
               $"Total Payable: ₹{totalPayable:N0}\n" +
               $"Total Interest: ₹{totalInterest:N0}\n" +
               $"(Principal: ₹{principal:N0}, Rate: {annualRate}%, Tenure: {tenureMonths} months)";
    }
}
```

---

## 4. Chatbot Service Implementation

```csharp
// src/VelocityCredit.Infrastructure/AI/SemanticKernelChatbotService.cs
public sealed class SemanticKernelChatbotService : IChatbotService
{
    private readonly Kernel _kernel;
    private readonly IChatCompletionService _chatService;

    public SemanticKernelChatbotService(IConfiguration config, IMediator mediator)
    {
        _kernel = ChatbotServiceFactory.CreateKernel(config, mediator);
        _chatService = _kernel.GetRequiredService<IChatCompletionService>();
    }

    public async Task<ChatResponse> ChatAsync(
        string userId,
        string message,
        List<ChatMessage>? history = null,
        CancellationToken ct = default)
    {
        var chatHistory = new ChatHistory(SystemPrompt);

        // Restore conversation history
        if (history is not null)
        {
            foreach (var msg in history)
            {
                chatHistory.Add(msg.Role == "user"
                    ? new ChatMessageContent(AuthorRole.User, msg.Content)
                    : new ChatMessageContent(AuthorRole.Assistant, msg.Content));
            }
        }

        chatHistory.AddUserMessage(message);

        var result = await _chatService.GetChatMessageContentAsync(
            chatHistory,
            new OpenAIPromptExecutionSettings
            {
                ToolCallBehavior = ToolCallBehavior.AutoInvokeKernelFunctions,
                MaxTokens = 1024,
                Temperature = 0.3  // Low temperature for factual lending responses
            },
            _kernel, ct);

        return new ChatResponse(
            Message: result.Content ?? string.Empty,
            ToolsUsed: result.Metadata?.ContainsKey("ToolCalls") == true
                ? (List<string>)result.Metadata["ToolCalls"]
                : []
        );
    }

    private const string SystemPrompt = """
        You are VeloBot, the AI assistant for Velocity Credit — an Indian digital lending platform.

        Your responsibilities:
        1. Answer questions about loan products (Personal, Business, Education, Emergency)
        2. Help borrowers check their eligibility
        3. Calculate EMIs and explain loan terms
        4. Answer FAQs about the application process, documents, and policies
        5. Guide users through the loan application journey

        Rules:
        - Always format currency in INR (₹) with Indian numbering (lakhs, crores)
        - Be empathetic but professional — these are financial decisions
        - Never make up interest rates or eligibility criteria — use the tools provided
        - If you don't know something, direct the user to support@velocitycredit.com
        - Never ask for Aadhaar numbers — they are never stored in plaintext (security policy)
        - Keep responses concise (under 200 words unless explaining a calculation)
        - Use simple English — many borrowers may not be native English speakers
        """;
}
```

---

## 5. RAG Enhancement Path (Post-Prototype)

### Phase 1 (Current): In-Memory Keyword Matching
- FAQ stored as `Dictionary<string, string>` in code
- Keyword overlap scoring for retrieval
- **Pros:** Zero dependencies, instant, free
- **Cons:** No semantic understanding

### Phase 2 (Next): In-Memory Embeddings
- Embed FAQ entries using `text-embedding-3-small` ($0.02/1M tokens)
- Store embeddings as `float[][]` in memory at startup
- Cosine similarity search at query time
- **For 200 FAQ entries:** <1ms latency, <$0.01 one-time embedding cost

### Phase 3 (Future): Vector Database
- Qdrant, Pinecone, or Azure AI Search
- Full semantic search with metadata filtering
- Support for dynamic FAQ updates without restart
- Only needed when FAQ corpus exceeds ~1,000 entries

---

## 6. API Endpoint

```csharp
// src/VelocityCredit.Api/Controllers/v1/ChatbotController.cs
[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
[ApiVersion("1.0")]
[Authorize]
public class ChatbotController : ControllerBase
{
    private readonly IMediator _mediator;

    [HttpPost("message")]
    public async Task<ActionResult<ApiResponse<ChatResponse>>> SendMessage(
        [FromBody] ChatRequest request,
        CancellationToken ct)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var query = new SendChatMessageQuery
        {
            UserId = userId!,
            Message = request.Message,
            ConversationHistory = request.History
        };

        var result = await _mediator.Send(query, ct);
        return result.IsSuccess
            ? Ok(ApiResponse<ChatResponse>.Success(result.Value!))
            : BadRequest(ApiResponse<ChatResponse>.Failure(result.Error!));
    }
}
```

---

## 7. Cost Projections

### Small-Scale (1,000 conversations/month)
| Component | Cost |
|-----------|------|
| GPT-5.4-nano API | ~$3/month |
| Embeddings (one-time) | <$0.01 |
| **Total** | **~$3/month** |

### Medium-Scale (50,000 conversations/month)
| Component | Cost |
|-----------|------|
| GPT-5.4-nano API | ~$145/month |
| Embeddings refresh | <$0.10/month |
| **Total** | **~$145/month** |

### Large-Scale (500,000 conversations/month)
| Component | Cost |
|-----------|------|
| GPT-5.4-nano API | ~$1,450/month |
| Vector DB (Qdrant) | ~$50/month |
| **Total** | **~$1,500/month** |

---

## 8. Testing Strategy

```csharp
// tests/VelocityCredit.UnitTests/Infrastructure/AI/ChatbotServiceTests.cs
public class ChatbotServiceTests
{
    [Fact]
    public async Task ChatAsync_LoanProductQuestion_ReturnsProductInfo()
    {
        // Arrange: Mock IMediator to return known products
        // Act: Send "What personal loan products are available?"
        // Assert: Response contains product details
    }

    [Fact]
    public async Task ChatAsync_EmiCalculation_ReturnsAccurateResult()
    {
        // Arrange: No external dependencies needed (pure math)
        // Act: Send "Calculate EMI for ₹5,00,000 at 12% for 24 months"
        // Assert: EMI ≈ ₹23,537
    }

    [Fact]
    public async Task ChatAsync_AadhaarQuestion_DoesNotAskForNumber()
    {
        // Arrange: System prompt prohibits asking for Aadhaar
        // Act: Send "Can you help me with my Aadhaar verification?"
        // Assert: Response does NOT ask for the Aadhaar number
    }
}
```
