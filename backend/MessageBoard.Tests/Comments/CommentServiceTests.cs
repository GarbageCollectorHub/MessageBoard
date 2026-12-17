using FluentValidation;
using MessageBoard.Application.Captcha;
using MessageBoard.Application.Comments;
using MessageBoard.Application.Comments.Attachments;
using MessageBoard.Application.Comments.Attachments.Models;
using MessageBoard.Application.Comments.DTOs;
using MessageBoard.Application.Comments.Exceptions;
using MessageBoard.Application.Comments.Queries;
using MessageBoard.Application.Comments.Validation;
using MessageBoard.Domain.Entities;
using MessageBoard.Infrastructure.Attachments;
using MessageBoard.Infrastructure.Captcha;
using MessageBoard.Tests.Comments.Attachments;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text;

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


    // Проверяем, что TXT-файл загружается в storage, а в ответе возвращаются
    // имя файла без пути, MIME-тип и фактический размер сохранённого файла.
    [Fact]
    public async Task CreateAsync_WithTextFile_UploadsFileAndReturnsFileDetails()
    {
        var storage = new TestAttachmentStorage();

        CommentService service = CreateService(new TestCommentRepository(), storage);

        // Слово «Тест» содержит 4 символа и занимает 8 байт в UTF-8.
        // Это позволяет отличить размер файла от количества символов.
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("Тест"));

        var upload = new CommentAttachmentUpload(
            @"C:\fakepath\note.txt",
            stream.Length,
            stream);

        CommentResponseDto response = await service.CreateAsync(CreateValidRequest(), upload);

        var saved = Assert.Single(storage.Uploads);

        Assert.NotNull(response.Attachment);
        Assert.Equal("note.txt", response.Attachment.FileName);
        Assert.Equal("text/plain", response.Attachment.ContentType);
        Assert.Equal(saved.Content.LongLength, response.Attachment.SizeBytes);
    }


    // При создании комментария без файла обращений к storage быть не должно,
    // а поле Attachment в возвращаемом DTO должно быть null.
    [Fact]
    public async Task CreateAsync_WithoutFile_ReturnsNullAttachmentAndDoesNotUploadFile()
    {
        var storage = new TestAttachmentStorage();

        CommentService service = CreateService(new TestCommentRepository(), storage);

        CommentResponseDto response = await service.CreateAsync(CreateValidRequest());

        Assert.Null(response.Attachment);
        Assert.Empty(storage.Uploads);
    }


    // Проверяем, что сервис получает содержимое файла из storage по ключу из БД
    // и возвращает его вместе с исходным именем файла и MIME-типом.
    [Fact]
    public async Task GetAttachmentAsync_WithFile_ReturnsSavedContentAndFileDetails()
    {
        const long commentId = 42;
        const string storageKey = "test-file-key";

        byte[] bytes = Encoding.UTF8.GetBytes("Тест");

        var storage = new TestAttachmentStorage();

        await storage.UploadAsync(storageKey, bytes, "text/plain", CancellationToken.None);

        var repository = new TestCommentRepository();

        repository.Attachments[commentId] = new CommentAttachment
        {
            StorageKey = storageKey,
            FileName = "test.txt",
            ContentType = "text/plain",
            SizeBytes = bytes.Length
        };

        CommentService service = CreateService(repository, storage);

        CommentAttachmentDownload? result = await service.GetAttachmentAsync(commentId);

        Assert.NotNull(result);

        await using Stream content = result.Content;

        Assert.Equal("test.txt", result.FileName);
        Assert.Equal("text/plain", result.ContentType);

        // Чтение потока также проверяет, что сервис не закрыл его перед возвратом результата.
        using var output = new MemoryStream();

        await content.CopyToAsync(output);

        Assert.Equal(bytes, output.ToArray());
    }


    // Если у комментария нет файла, сервис должен вернуть null без обращения к storage.
    // Любую попытку чтения файла обнаружит UnexpectedAttachmentStorage.
    [Fact]
    public async Task GetAttachmentAsync_WithoutFile_ReturnsNullWithoutReadingStorage()
    {
        CommentService service = CreateService(new TestCommentRepository());

        Assert.Null(await service.GetAttachmentAsync(42));
    }


    // Нулевой и отрицательный ID должны приводить к ошибке валидации по полю commentId.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetAttachmentAsync_InvalidId_ThrowsValidationException(long commentId)
    {
        CommentService service = CreateService(new TestCommentRepository());

        var error = await Assert.ThrowsAsync<ValidationException>(
            () => service.GetAttachmentAsync(commentId));

        Assert.Contains(error.Errors, item => item.PropertyName == "commentId");
    }


    // Файл прикреплён к комментарию с ID 10.
    // При запросе файла для комментария с ID 42 сервис должен вернуть null.
    [Fact]
    public async Task GetAttachmentAsync_FileBelongsToAnotherComment_ReturnsNull()
    {
        var repository = new TestCommentRepository();

        repository.Attachments[10] = new CommentAttachment
        {
            StorageKey = "another-file-key",
            FileName = "another.txt",
            ContentType = "text/plain",
            SizeBytes = 100
        };

        CommentService service = CreateService(repository);

        Assert.Null(await service.GetAttachmentAsync(42));
    }


    // 
    public void Dispose() => _captchaCodes.Dispose();


    private CommentService CreateService(
        ICommentRepository repository, ICommentAttachmentStorage? storage = null)
    {
        var captchaService = new CaptchaService(new TestCaptchaImageRenderer(), _captchaCodes);

        // Если тест не передал хранилище, считаем любое обращение к нему ошибкой.
        // Так тест обнаружит неожиданную попытку сохранить или прочитать файл.
        var attachmentService = new CommentAttachmentService(
            new ImageAttachmentProcessor(), storage ?? new UnexpectedAttachmentStorage());

        return new CommentService(
            commentRepository: repository,
            validator: new CreateCommentRequestDtoValidator(),
            getCommentsValidator: new GetCommentsRequestDtoValidator(),
            captchaService: captchaService,
            attachmentService: attachmentService,
            logger: NullLogger<CommentService>.Instance);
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


    // Используется в тестах, где сервис не должен обращаться к storage.
    // Любая попытка сохранить или прочитать файл приведёт к ошибке теста.
    private sealed class UnexpectedAttachmentStorage : ICommentAttachmentStorage
    {
        public Task UploadAsync(string storageKey, byte[] content, string contentType, CancellationToken ct)
        {
            throw new InvalidOperationException("These tests should not upload files.");
        }


        public Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct)
        {
            throw new InvalidOperationException("These tests should not read files.");
        }
    }


    private sealed class TestCaptchaImageRenderer : ICaptchaImageRenderer
    {
        public byte[] RenderPng(string captchaCode)
        {
            throw new NotSupportedException("These tests use saved CAPTCHA codes.");
        }
    }


    // Заменяет БД в тестах и позволяет проверить обращения к методам записи.
    private sealed class TestCommentRepository : ICommentRepository
    {
        public bool AddCalled { get; private set; }

        public bool SaveChangesCalled { get; private set; }

        // Метаданные прикреплённых файлов с доступом по ID комментария.
        public Dictionary<long, CommentAttachment> Attachments { get; } = [];


        public void Add(Comment comment)
        {
            AddCalled = true;
        }


        public Task<bool> ExistsByIdAsync(long id, CancellationToken ct = default)
        {
            return Task.FromResult(false);
        }


        public Task<CommentAttachment?> GetAttachmentAsync(long commentId, CancellationToken ct = default)
        {
            Attachments.TryGetValue(commentId, out CommentAttachment? attachment);

            return Task.FromResult(attachment);
        }


        public Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            SaveChangesCalled = true;

            return Task.FromResult(1);
        }


        public Task<CommentPageResponseDto> GetRootPageAsync(
            GetCommentsRequestDto request, CancellationToken ct = default)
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