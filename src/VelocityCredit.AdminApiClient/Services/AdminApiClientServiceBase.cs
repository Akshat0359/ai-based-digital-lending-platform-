using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using VelocityCredit.AdminApiClient.Exceptions;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// Base class for API client services providing common HTTP operations.
/// </summary>
public abstract class AdminApiClientServiceBase
{
    private readonly HttpClient _httpClient;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminApiClientServiceBase"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    protected AdminApiClientServiceBase(HttpClient httpClient, ILogger logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    /// <summary>
    /// Gets the base path for the API endpoint (e.g., "products", "users").
    /// </summary>
    protected abstract string BasePath { get; }

    /// <summary>
    /// Sends a GET request and returns the response data.
    /// </summary>
    /// <typeparam name="TResponse">The type of the response data.</typeparam>
    /// <param name="endpoint">The endpoint path relative to the base path.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The API response containing the requested data.</returns>
    /// <exception cref="ResourceNotFoundException">Thrown when the resource is not found (404).</exception>
    /// <exception cref="AuthorizationException">Thrown when authorization fails (401/403).</exception>
    /// <exception cref="ServerException">Thrown when a server error occurs (5xx).</exception>
    /// <exception cref="NetworkException">Thrown when a network error occurs.</exception>
    /// <exception cref="ApiClientException">Thrown for other API errors.</exception>
    protected async Task<ApiResponse<TResponse>> GetAsync<TResponse>(
        string endpoint,
        CancellationToken cancellationToken = default)
    {
        var uri = BuildUri(endpoint);
        _logger.LogDebug("Sending GET request to {Uri}", uri);

        try
        {
            var response = await _httpClient.GetAsync(uri, cancellationToken);

            _logger.LogDebug(
                "GET request to {Uri} completed with status {StatusCode}",
                uri,
                (int)response.StatusCode);

            return await ProcessResponseAsync<TResponse>(response, cancellationToken);
        }
        catch (Exception ex) when (ex is not ApiClientException)
        {
            _logger.LogError(ex, "Error during GET request to {Uri}", uri);
            return HandleException<TResponse>(ex);
        }
    }

    /// <summary>
    /// Sends a POST request with a request body and returns the response data.
    /// </summary>
    /// <typeparam name="TRequest">The type of the request data.</typeparam>
    /// <typeparam name="TResponse">The type of the response data.</typeparam>
    /// <param name="endpoint">The endpoint path relative to the base path.</param>
    /// <param name="request">The request data.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The API response containing the created resource.</returns>
    /// <exception cref="ValidationException">Thrown when validation fails (400).</exception>
    /// <exception cref="AuthorizationException">Thrown when authorization fails (401/403).</exception>
    /// <exception cref="ServerException">Thrown when a server error occurs (5xx).</exception>
    /// <exception cref="NetworkException">Thrown when a network error occurs.</exception>
    /// <exception cref="ApiClientException">Thrown for other API errors.</exception>
    protected async Task<ApiResponse<TResponse>> PostAsync<TRequest, TResponse>(
        string endpoint,
        TRequest request,
        CancellationToken cancellationToken = default)
    {
        var uri = BuildUri(endpoint);
        _logger.LogDebug("Sending POST request to {Uri}", uri);

        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                uri,
                request,
                _jsonOptions,
                cancellationToken);

            _logger.LogDebug(
                "POST request to {Uri} completed with status {StatusCode}",
                uri,
                (int)response.StatusCode);

            return await ProcessResponseAsync<TResponse>(response, cancellationToken);
        }
        catch (Exception ex) when (ex is not ApiClientException)
        {
            _logger.LogError(ex, "Error during POST request to {Uri}", uri);
            return HandleException<TResponse>(ex);
        }
    }

    /// <summary>
    /// Sends a PUT request with a request body and returns the response data.
    /// </summary>
    /// <typeparam name="TRequest">The type of the request data.</typeparam>
    /// <typeparam name="TResponse">The type of the response data.</typeparam>
    /// <param name="endpoint">The endpoint path relative to the base path.</param>
    /// <param name="request">The request data.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The API response containing the updated resource.</returns>
    /// <exception cref="ResourceNotFoundException">Thrown when the resource is not found (404).</exception>
    /// <exception cref="ValidationException">Thrown when validation fails (400).</exception>
    /// <exception cref="AuthorizationException">Thrown when authorization fails (401/403).</exception>
    /// <exception cref="ServerException">Thrown when a server error occurs (5xx).</exception>
    /// <exception cref="NetworkException">Thrown when a network error occurs.</exception>
    /// <exception cref="ApiClientException">Thrown for other API errors.</exception>
    protected async Task<ApiResponse<TResponse>> PutAsync<TRequest, TResponse>(
        string endpoint,
        TRequest request,
        CancellationToken cancellationToken = default)
    {
        var uri = BuildUri(endpoint);
        _logger.LogDebug("Sending PUT request to {Uri}", uri);

        try
        {
            var response = await _httpClient.PutAsJsonAsync(
                uri,
                request,
                _jsonOptions,
                cancellationToken);

            _logger.LogDebug(
                "PUT request to {Uri} completed with status {StatusCode}",
                uri,
                (int)response.StatusCode);

            return await ProcessResponseAsync<TResponse>(response, cancellationToken);
        }
        catch (Exception ex) when (ex is not ApiClientException)
        {
            _logger.LogError(ex, "Error during PUT request to {Uri}", uri);
            return HandleException<TResponse>(ex);
        }
    }

    /// <summary>
    /// Sends a DELETE request and returns the response.
    /// </summary>
    /// <param name="endpoint">The endpoint path relative to the base path.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The API response indicating success or failure.</returns>
    /// <exception cref="ResourceNotFoundException">Thrown when the resource is not found (404).</exception>
    /// <exception cref="AuthorizationException">Thrown when authorization fails (401/403).</exception>
    /// <exception cref="ServerException">Thrown when a server error occurs (5xx).</exception>
    /// <exception cref="NetworkException">Thrown when a network error occurs.</exception>
    /// <exception cref="ApiClientException">Thrown for other API errors.</exception>
    protected async Task<ApiResponse<bool>> DeleteAsync(
        string endpoint,
        CancellationToken cancellationToken = default)
    {
        var uri = BuildUri(endpoint);
        _logger.LogDebug("Sending DELETE request to {Uri}", uri);

        try
        {
            var response = await _httpClient.DeleteAsync(uri, cancellationToken);

            _logger.LogDebug(
                "DELETE request to {Uri} completed with status {StatusCode}",
                uri,
                (int)response.StatusCode);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Resource deleted successfully at {Uri}", uri);
                return ApiResponse<bool>.Ok(true, "Resource deleted successfully");
            }

            await ThrowForStatusCodeAsync(response, cancellationToken);

            // This line won't be reached due to the throw above, but keeps the compiler happy
            return ApiResponse<bool>.Fail("Request failed");
        }
        catch (Exception ex) when (ex is not ApiClientException)
        {
            _logger.LogError(ex, "Error during DELETE request to {Uri}", uri);
            return HandleException<bool>(ex);
        }
    }

    /// <summary>
    /// Sends a DELETE request with a request body and returns the response data.
    /// </summary>
    /// <typeparam name="TRequest">The type of the request data.</typeparam>
    /// <typeparam name="TResponse">The type of the response data.</typeparam>
    /// <param name="endpoint">The endpoint path relative to the base path.</param>
    /// <param name="request">The request data.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The API response containing the result.</returns>
    protected async Task<ApiResponse<TResponse>> DeleteWithBodyAsync<TRequest, TResponse>(
        string endpoint,
        TRequest request,
        CancellationToken cancellationToken = default)
    {
        var uri = BuildUri(endpoint);
        _logger.LogDebug("Sending DELETE request with body to {Uri}", uri);

        try
        {
            var httpRequest = new HttpRequestMessage(HttpMethod.Delete, uri)
            {
                Content = JsonContent.Create(request, options: _jsonOptions)
            };

            var response = await _httpClient.SendAsync(httpRequest, cancellationToken);

            _logger.LogDebug(
                "DELETE request to {Uri} completed with status {StatusCode}",
                uri,
                (int)response.StatusCode);

            return await ProcessResponseAsync<TResponse>(response, cancellationToken);
        }
        catch (Exception ex) when (ex is not ApiClientException)
        {
            _logger.LogError(ex, "Error during DELETE request to {Uri}", uri);
            return HandleException<TResponse>(ex);
        }
    }

    /// <summary>
    /// Sends a multipart/form-data POST request for file uploads and returns the response data.
    /// </summary>
    /// <typeparam name="TResponse">The type of the response data.</typeparam>
    /// <param name="endpoint">The endpoint path relative to the base path.</param>
    /// <param name="content">The multipart form data content to send.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The API response containing the created resource.</returns>
    /// <exception cref="ValidationException">Thrown when validation fails (400).</exception>
    /// <exception cref="AuthorizationException">Thrown when authorization fails (401/403).</exception>
    /// <exception cref="ServerException">Thrown when a server error occurs (5xx).</exception>
    /// <exception cref="NetworkException">Thrown when a network error occurs.</exception>
    /// <exception cref="ApiClientException">Thrown for other API errors.</exception>
    protected async Task<ApiResponse<TResponse>> PostMultipartAsync<TResponse>(
        string endpoint,
        MultipartFormDataContent content,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var uri = BuildUri(endpoint);
        _logger.LogDebug("Sending multipart POST request to {Uri}", uri);

        try
        {
            var response = await _httpClient.PostAsync(uri, content, cancellationToken);

            _logger.LogDebug(
                "Multipart POST request to {Uri} completed with status {StatusCode}",
                uri,
                (int)response.StatusCode);

            return await ProcessResponseAsync<TResponse>(response, cancellationToken);
        }
        catch (Exception ex) when (ex is not ApiClientException)
        {
            _logger.LogError(ex, "Error during multipart POST request to {Uri}", uri);
            return HandleException<TResponse>(ex);
        }
    }

    /// <summary>
    /// Sends a GET request and returns the raw response bytes (suitable for file downloads).
    /// </summary>
    /// <param name="endpoint">The endpoint path relative to the base path.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The raw byte content of the response.</returns>
    /// <exception cref="ResourceNotFoundException">Thrown when the resource is not found (404).</exception>
    /// <exception cref="AuthorizationException">Thrown when authorization fails (401/403).</exception>
    /// <exception cref="ServerException">Thrown when a server error occurs (5xx).</exception>
    /// <exception cref="NetworkException">Thrown when a network error occurs.</exception>
    /// <exception cref="ApiClientException">Thrown for other API errors.</exception>
    protected async Task<byte[]> GetBytesAsync(
        string endpoint,
        CancellationToken cancellationToken = default)
    {
        var uri = BuildUri(endpoint);
        _logger.LogDebug("Sending GET (bytes) request to {Uri}", uri);

        try
        {
            var response = await _httpClient.GetAsync(uri, cancellationToken);

            _logger.LogDebug(
                "GET (bytes) request to {Uri} completed with status {StatusCode}",
                uri,
                (int)response.StatusCode);

            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadAsByteArrayAsync(cancellationToken);
            }

            await ThrowForStatusCodeAsync(response, cancellationToken);

            // Unreachable but keeps the compiler happy
            return [];
        }
        catch (Exception ex) when (ex is not ApiClientException)
        {
            _logger.LogError(ex, "Error during GET (bytes) request to {Uri}", uri);
            throw new NetworkException($"Network error during download from {uri}", ex);
        }
    }

    /// <summary>
    /// Sends a GET request and returns the raw response bytes together with
    /// the HTTP <c>Content-Type</c> and <c>Content-Disposition</c> filename.
    /// Used for file download endpoints where the caller needs to preserve
    /// the server-reported MIME type (e.g. for building <c>data:</c> URLs).
    /// </summary>
    protected async Task<(byte[] Content, string ContentType, string? FileName)> GetRawAsync(
        string endpoint,
        CancellationToken cancellationToken = default)
    {
        var uri = BuildUri(endpoint);
        _logger.LogDebug("Sending GET (raw) request to {Uri}", uri);

        try
        {
            using var response = await _httpClient.GetAsync(uri, cancellationToken);

            _logger.LogDebug(
                "GET (raw) request to {Uri} completed with status {StatusCode}",
                uri,
                (int)response.StatusCode);

            if (response.IsSuccessStatusCode)
            {
                var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                var contentType = response.Content.Headers.ContentType?.MediaType
                    ?? "application/octet-stream";
                var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                    ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"');
                return (bytes, contentType, fileName);
            }

            await ThrowForStatusCodeAsync(response, cancellationToken);
            return ([], "application/octet-stream", null); // unreachable
        }
        catch (Exception ex) when (ex is not ApiClientException)
        {
            _logger.LogError(ex, "Error during GET (raw) request to {Uri}", uri);
            throw new NetworkException($"Network error during download from {uri}", ex);
        }
    }

    /// <summary>
    /// Builds a complete URI from the base path and endpoint.
    /// </summary>
    private string BuildUri(string endpoint)
    {
        var trimmedEndpoint = endpoint.TrimStart('/');

        // If endpoint starts with query string, don't add separator slash
        if (trimmedEndpoint.StartsWith('?'))
        {
            return $"{BasePath}{trimmedEndpoint}";
        }

        return string.IsNullOrWhiteSpace(trimmedEndpoint)
            ? BasePath
            : $"{BasePath}/{trimmedEndpoint}";
    }

    /// <summary>
    /// Processes the HTTP response and deserializes the content.
    /// </summary>
    private async Task<ApiResponse<T>> ProcessResponseAsync<T>(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            try
            {
                var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<T>>(
                    _jsonOptions,
                    cancellationToken);

                if (apiResponse == null)
                {
                    _logger.LogWarning(
                        "Received null response from server for {RequestUri}",
                        response.RequestMessage?.RequestUri);
                    return ApiResponse<T>.Fail("Received null response from server");
                }

                _logger.LogDebug(
                    "Successfully deserialized response from {RequestUri}. Success: {Success}",
                    response.RequestMessage?.RequestUri,
                    apiResponse.Success);

                return apiResponse;
            }
            catch (JsonException ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to deserialize response from {RequestUri}. StatusCode: {StatusCode}",
                    response.RequestMessage?.RequestUri,
                    (int)response.StatusCode);

                throw new ApiClientException(
                    "Failed to deserialize response from server",
                    (int)response.StatusCode,
                    ex);
            }
        }

        await ThrowForStatusCodeAsync(response, cancellationToken);

        // This line won't be reached due to the throw above, but keeps the compiler happy
        return ApiResponse<T>.Fail("Request failed");
    }

    /// <summary>
    /// Throws an appropriate exception based on the HTTP status code.
    /// </summary>
    private async Task ThrowForStatusCodeAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var statusCode = (int)response.StatusCode;
        var requestUri = response.RequestMessage?.RequestUri;
        string errorContent;

        try
        {
            errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to read error response content from {RequestUri}", requestUri);
            errorContent = "Unable to read error response";
        }

        var errorMessage = $"Request failed with status {statusCode} ({response.StatusCode})";

        // Try to parse as ApiResponse to get structured errors
        IEnumerable<string>? errors = null;
        try
        {
            var errorResponse = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
                _jsonOptions,
                cancellationToken);

            if (errorResponse?.Errors != null)
            {
                errors = errorResponse.Errors;
            }
            else if (!string.IsNullOrWhiteSpace(errorResponse?.Message))
            {
                errorMessage = errorResponse.Message;
            }
        }
        catch
        {
            // If we can't parse as ApiResponse, use raw content
            if (!string.IsNullOrWhiteSpace(errorContent))
            {
                errors = new[] { errorContent };
            }
        }

        // Log the error before throwing
        _logger.LogWarning(
            "Request to {RequestUri} failed with status {StatusCode}. Message: {ErrorMessage}, Errors: {Errors}",
            requestUri,
            statusCode,
            errorMessage,
            errors != null ? string.Join(", ", errors) : "None");

        // Extract error code from errors list (Phase 5 error codes like RECON_IN_PROGRESS)
        var errorCode = errors?.FirstOrDefault(e =>
            e.All(c => char.IsUpper(c) || c == '_'));

        // Parse Retry-After header for rate limit responses
        int? retryAfterSeconds = null;
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            if (response.Headers.RetryAfter?.Delta is { } retryDelta)
            {
                retryAfterSeconds = (int)retryDelta.TotalSeconds;
            }
            else if (response.Headers.RetryAfter?.Date is { } retryDate)
            {
                var retryDelay = retryDate - System.DateTimeOffset.UtcNow;
                retryAfterSeconds = (int)System.Math.Max(0, retryDelay.TotalSeconds);
            }
        }

        throw response.StatusCode switch
        {
            HttpStatusCode.BadRequest => new ValidationException(errorMessage, errors),
            HttpStatusCode.Unauthorized => new AuthorizationException(errorMessage, 401),
            HttpStatusCode.Forbidden => new AuthorizationException(errorMessage, 403),
            HttpStatusCode.NotFound => new ResourceNotFoundException(errorMessage),
            HttpStatusCode.Conflict => new ConflictException(errorMessage, errorCode, errors),
            HttpStatusCode.UnprocessableEntity => new ValidationException(errorMessage, errors),
            HttpStatusCode.TooManyRequests => new RateLimitExceededException(
                errorMessage, retryAfterSeconds, errorCode, errors),
            >= HttpStatusCode.InternalServerError => new ServerException(errorMessage, statusCode, errors),
            _ => new ApiClientException(errorMessage, statusCode, errors)
        };
    }

    /// <summary>
    /// Handles exceptions and returns a failed API response.
    /// </summary>
    private ApiResponse<T> HandleException<T>(Exception ex)
    {
        if (ex is HttpRequestException httpEx)
        {
            _logger.LogError(httpEx, "Network error occurred during HTTP request");
            return ApiResponse<T>.Fail(
                "Network error occurred while processing the request",
                new[] { httpEx.Message });
        }

        if (ex is TaskCanceledException or OperationCanceledException)
        {
            _logger.LogWarning(ex, "Request was cancelled or timed out");
            return ApiResponse<T>.Fail(
                "Request was cancelled or timed out",
                new[] { ex.Message });
        }

        _logger.LogError(ex, "Unexpected error occurred during HTTP request");
        return ApiResponse<T>.Fail(
            "An unexpected error occurred while processing the request",
            new[] { ex.Message });
    }
}
