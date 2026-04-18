using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Full-page AI Chatbot page (Screen 36).
/// Features a conversation sidebar and message area with real-time chat.
/// </summary>
public partial class ChatbotPage : ComponentBase
{
    private List<ChatConversationDto> conversations = [];
    private List<ChatMessageDisplayDto> messages = [];
    private Guid? activeConversationId;
    private string messageText = string.Empty;
    private bool isLoadingConversations = true;
    private bool isLoadingMessages;
    private bool isSending;
    private string? errorMessage;
    private bool showMobileSidebar;
    private AiStatusDto? aiStatus;

    /// <summary>True when the chatbot is running from the hard-coded FAQ plugin only.</summary>
    private bool IsFaqFallback =>
        string.Equals(aiStatus?.ChatbotMode, "FaqFallback", StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets or sets the chatbot API client.</summary>
    [Inject]
    public IChatbotApiClient ChatbotApiClient { get; set; } = default!;

    /// <summary>Gets or sets the AI status API client (used for the fallback banner).</summary>
    [Inject]
    public IAiApiClient AiApiClient { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        // Fire both in parallel — neither call blocks the other, and a failure
        // to fetch the status banner should not prevent the chat from loading.
        var statusTask = LoadAiStatusAsync();
        var conversationsTask = LoadConversationsAsync();
        await Task.WhenAll(statusTask, conversationsTask);
    }

    private async Task LoadAiStatusAsync()
    {
        try
        {
            var response = await AiApiClient.GetStatusAsync();
            if (response.Success && response.Data is not null)
            {
                aiStatus = response.Data;
            }
        }
        catch
        {
            // Best-effort: if we can't determine status, simply skip the banner
            // rather than surfacing a confusing error to the user.
            aiStatus = null;
        }
    }

    private async Task LoadConversationsAsync()
    {
        isLoadingConversations = true;
        try
        {
            var response = await ChatbotApiClient.GetConversationsAsync();
            if (response.Success && response.Data is not null)
            {
                conversations = response.Data;
                if (conversations.Count > 0 && activeConversationId is null)
                {
                    await SelectConversationAsync(conversations[0].Id);
                }
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"Failed to load conversations: {ex.Message}";
        }
        finally
        {
            isLoadingConversations = false;
        }
    }

    internal async Task SelectConversationAsync(Guid conversationId)
    {
        activeConversationId = conversationId;
        showMobileSidebar = false;
        isLoadingMessages = true;
        errorMessage = null;

        try
        {
            var response = await ChatbotApiClient.GetConversationMessagesAsync(conversationId);
            if (response.Success && response.Data is not null)
            {
                messages = response.Data;
            }
            else
            {
                errorMessage = "Failed to load messages.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isLoadingMessages = false;
        }
    }

    internal async Task SendMessageAsync()
    {
        if (isSending) return;
        if (string.IsNullOrWhiteSpace(messageText)) return;

        var text = messageText.Trim();
        messageText = string.Empty;
        isSending = true;
        errorMessage = null;

        try
        {
            var request = new ChatRequest
            {
                Message = text,
                ConversationId = activeConversationId
            };

            var response = await ChatbotApiClient.SendMessageAsync(request);
            if (response.Success && response.Data is not null)
            {
                activeConversationId = response.Data.ConversationId;

                // Append user message + bot response
                messages.Add(new ChatMessageDisplayDto
                {
                    Id = Guid.NewGuid(),
                    Role = "user",
                    Content = text,
                    SentAt = DateTimeOffset.UtcNow
                });
                messages.Add(new ChatMessageDisplayDto
                {
                    Id = Guid.NewGuid(),
                    Role = "assistant",
                    Content = response.Data.Message,
                    SentAt = response.Data.Timestamp,
                    ToolsUsed = response.Data.ToolsUsed
                });

                // Refresh conversation list
                await LoadConversationsAsync();
            }
            else
            {
                errorMessage = response.Message ?? "Failed to send message.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isSending = false;
        }
    }

    internal async Task HandleKeyPress(KeyboardEventArgs e)
    {
        if (e.Key == "Enter" && !e.ShiftKey)
        {
            await SendMessageAsync();
        }
    }

    internal void StartNewConversation()
    {
        activeConversationId = null;
        messages = [];
        messageText = string.Empty;
        showMobileSidebar = false;
    }

    private void ToggleMobileSidebar()
    {
        showMobileSidebar = !showMobileSidebar;
    }
}
