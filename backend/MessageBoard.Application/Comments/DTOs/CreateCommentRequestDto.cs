namespace MessageBoard.Application.Comments.DTOs;


public record CreateCommentRequestDto
{
    public string? UserName { get; init; }

    public string? Email { get; init; }

    public string? HomePage { get; init; }

    public string? Text { get; init; }

    public long? ParentId { get; init; }


    public Guid CaptchaId { get; init; }
    public string? CaptchaText { get; init; }

}