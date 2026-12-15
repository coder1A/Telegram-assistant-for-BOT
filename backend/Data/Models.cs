namespace SupportBot.Data;

// API javoblarida maydonlar snake_case ko'rinishida qaytadi (Program.cs dagi JSON sozlamasi).

public sealed record UserRecord(
    long UserId, string? Username, string? FullName, long? TopicId, string? State,
    long? IsActive, long? BotId, string? CreatedAt, string? UpdatedAt);

public sealed record HolidayRecord(long Id, string Date, string Name, long? BotId);

public sealed record MessageRecord(
    long Id, long UserId, string Direction, string? ContentType, string? Content, string? Caption,
    long? OperatorId, string? CreatedAt, long? BotId);

public sealed record ChatRecord(
    long UserId, string? Username, string? FullName, long? IsActive, string? State,
    string? LastMessage, string? LastMessageType, string? LastMessageTime, long UnreadCount);

public sealed record OperatorRecord(
    long Id, string Username, string? FullName, string? PasswordHash, string? TotpSecret,
    string? PlatformRole, long? IsActive, string? LastLogin, string? CreatedAt);

public sealed record OperatorBotMapping(
    long OperatorId, long BotId, string Username, string? FullName, string BotName);

public sealed record CannedResponseRecord(
    long Id, string Title, string Text, string? Category, string? CreatedAt);

public sealed record BotRecord(
    long Id, string Name, string Token, string? Username, long GroupId, string? Description,
    string? Color, string? FaqText, long? IsActive, string? CreatedAt)
{
    /// <summary>Botning hozirgi (runtime) holati - bazada saqlanmaydi.</summary>
    public bool IsRunning { get; init; }
}

public sealed record BotStats(long TotalUsers, long ActiveUsers, long ConnectedUsers);

public sealed record DashboardStats(
    long TotalUsers, long TodayNewUsers, long TotalMessages, long TodayMessages,
    long UnansweredChats, long ActiveChats);
