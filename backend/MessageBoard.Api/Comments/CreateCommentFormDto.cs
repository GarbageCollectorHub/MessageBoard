using MessageBoard.Application.Comments.DTOs;



namespace MessageBoard.Api.Comments;


public sealed record CreateCommentFormDto : CreateCommentRequestDto
{
    public IFormFile? Attachment { get; init; }
}