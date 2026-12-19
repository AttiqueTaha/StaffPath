namespace TalentMatch.Application.Abstractions;

public interface IConversationStore
{
    List<ChatMessage> GetHistory(string conversationId);
    void Append(string conversationId, ChatMessage question, ChatMessage answer);
}
