using FluentValidation;
using MessageBoard.Application.Captcha;
using MessageBoard.Application.Comments;
using MessageBoard.Application.Comments.Attachments;
using MessageBoard.Application.Comments.DTOs;
using MessageBoard.Application.Comments.Exceptions;
using MessageBoard.Application.Comments.Queries;
using MessageBoard.Application.Comments.Validation;
using MessageBoard.Domain.Entities;
using MessageBoard.Infrastructure.Attachments;
using MessageBoard.Infrastructure.Captcha;
using Microsoft.Extensions.Logging.Abstractions;

namespace MessageBoard.Tests.Comments;

public class CommentServiceTests : IDisposable
{
    private const string CaptchaCode = "AB234C";
    private readonly MemoryCaptchaCodeStore _captchaCodes = new();


    // Ошибка в форме не должна приводить к сохранению комментария.
    [Fact]
    public async Task CreateAsync_InvalidRequest_DoesNotSaveComment()
    {
        var repository = new TestCommentRepository();
        CommentService service = CreateService(repository);
        CreateCommentRequestDto request = CreateValidRequest() with { UserName = "Test User" };

        ValidationException error = await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(request));

        Assert.Contains(error.Errors, item => item.PropertyName == nameof(request.UserName));
        Assert.False(repository.AddCalled);
        Assert.False(repository.SaveChangesCalled);
    }


    // Ответ на отсутствующий комментарий отклоняется до сохранения.
    [Fact]
    public async Task CreateAsync_ParentNotFound_DoesNotSaveComment()
    {
        var repository = new TestCommentRepository();
        CommentService service = CreateService(repository);
        CreateCommentRequestDto request = CreateValidRequest() with { ParentId = 123 };

        await Assert.ThrowsAsync<ParentCommentNotFoundException>(() => service.CreateAsync(request));

        Assert.False(repository.AddCalled);
        Assert.False(repository.SaveChangesCalled);
    }


    // Верный код принимается без учёта регистра и действует только один раз.
    [Fact]
    public async Task CreateAsync_CorrectCaptcha_SavesCommentOnlyOnce()
    {
        var repository = new TestCommentRepository();
        CommentService service = CreateService(repository);
        CreateCommentRequestDto request = CreateValidRequest() with { CaptchaText = "ab234c" };

        await service.CreateAsync(request);
        Assert.True(repository.SaveChangesCalled);

        ValidationException error = await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(request));
        Assert.Contains(error.Errors, item => item.PropertyName == nameof(request.CaptchaText));
    }


    // Даже после неверного ответа тот же ID использовать повторно нельзя.
    [Fact]
    public async Task CreateAsync_WrongCaptcha_RejectsRetryWithSameId()
    {
        var repository = new TestCommentRepository();
        CommentService service = CreateService(repository);
        CreateCommentRequestDto request = CreateValidRequest();
        CreateCommentRequestDto wrongAnswer = request with { CaptchaText = "999999" };

        ValidationException firstError = await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(wrongAnswer));
        ValidationException retryError = await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(request));

        Assert.Contains(firstError.Errors, item => item.PropertyName == nameof(request.CaptchaText));
        Assert.Contains(retryError.Errors, item => item.PropertyName == nameof(request.CaptchaText));
        Assert.False(repository.AddCalled);
        Assert.False(repository.SaveChangesCalled);
    }


    // 
    public void Dispose() => _captchaCodes.Dispose();


    private CommentService CreateService(ICommentRepository repository)
    {
        var captchaService = new CaptchaService(new TestCaptchaImageRenderer(), _captchaCodes);
        var attachmentService = new CommentAttachmentService(new ImageAttachmentProcessor(), new UnexpectedAttachmentStorage());

        return new CommentService(
            commentRepository: repository,
            validator: new CreateCommentRequestDtoValidator(),
            getCommentsValidator: new GetCommentsRequestDtoValidator(),
            captchaService: captchaService,
            attachmentService: attachmentService,
            logger: NullLogger<CommentService>.Instance
            );

    }

    private CreateCommentRequestDto CreateValidRequest()
    {
        Guid captchaId = Guid.NewGuid();
        Assert.True(_captchaCodes.TryStore(captchaId, CaptchaCode, TimeSpan.FromMinutes(5)));

        return new CreateCommentRequestDto
        {
            UserName = "TestUser",
            Email = "test@example.com",
            Text = "Test message",
            CaptchaId = captchaId,
            CaptchaText = CaptchaCode
        };
    }


    // Эти тесты создают комментарии без прикреплённых файлов.
    // Любая попытка загрузки файла должна приводить к ошибке.
    private sealed class UnexpectedAttachmentStorage : ICommentAttachmentStorage
    {
        public Task UploadAsync(string storageKey, byte[] content, string contentType, CancellationToken ct)
        {
            throw new InvalidOperationException("These tests should not upload files.");
        }
    }


    private sealed class TestCaptchaImageRenderer : ICaptchaImageRenderer
    {
        public byte[] RenderPng(string captchaCode)
        {
            throw new NotSupportedException("These tests use saved CAPTCHA codes.");
        }
    }


    // Заменяет БД в тестах и отмечает обращения к методам записи.
    private sealed class TestCommentRepository : ICommentRepository
    {
        public bool AddCalled { get; private set; }
        public bool SaveChangesCalled { get; private set; }

        public void Add(Comment comment)
        {
            AddCalled = true;
        }

        public Task<bool> ExistsByIdAsync(long id, CancellationToken ct = default)
        {
            return Task.FromResult(false);
        }

        public Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            SaveChangesCalled = true;
            return Task.FromResult(1);
        }

        public Task<CommentPageResponseDto> GetRootPageAsync(GetCommentsRequestDto request, CancellationToken ct = default)
        {
            throw new NotSupportedException("Reading comments is not used in these tests.");
        }

        public Task<IReadOnlyList<CommentResponseDto>> GetRepliesAsync(
            long parentId, CommentReplyCursor? cursor, int limit, CancellationToken ct = default)
        {
            throw new NotSupportedException("Reading replies is not used in these tests.");
        }
    }


}