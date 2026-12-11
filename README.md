# MessageBoard

MessageBoard is a .NET 10 Web API for a comment board with nested replies.
You can browse comments, open reply threads, and post as a guest.

## Features

- Browse top-level comments 25 at a time. Sort by name, email, or date.
  The newest comments come first by default.
- Open a thread to load up to 10 direct replies at a time, oldest first.
  Each reply can have replies of its own.
- Post a comment or reply with a single-use CAPTCHA. Each code expires after five minutes.
- Format comments with `<a>`, `<code>`, `<i>`, and `<strong>`.

## Run locally

You need the .NET 10 SDK and a SQL Server or Azure SQL database
with an account that can apply migrations.

Install the EF Core CLI if needed:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.14
```

From the repository root, run the commands below.
Replace `YOUR_CONNECTION_STRING` with your database connection string.

```powershell
cd backend
dotnet dev-certs https --trust
dotnet user-secrets set "ConnectionStrings:MessageBoard" "YOUR_CONNECTION_STRING" --project MessageBoard.Api
dotnet ef database update --project MessageBoard.Infrastructure --startup-project MessageBoard.Api -- --environment Development
dotnet run --project MessageBoard.Api --launch-profile https
```

### Local file storage

Start [Azurite](https://learn.microsoft.com/en-us/azure/storage/common/storage-install-azurite) before uploading files locally.
From the `backend` directory, set the storage connection string:

```powershell
dotnet user-secrets set "ConnectionStrings:Attachments" "UseDevelopmentStorage=true" --project MessageBoard.Api
```

In Visual Studio, you can also open **Manage User Secrets** for `MessageBoard.Api` and add
`"Attachments": "UseDevelopmentStorage=true"` inside `ConnectionStrings`.

The API creates the `comment-attachments` container on the first upload if it does not exist.
You can read and post comments without files while Azurite is offline.

## Try it in Swagger

Open [Swagger UI](https://localhost:7238/swagger).

1. Open `POST /api/comments` and click **Try it out**. Edit the sample fields as needed.
2. Enter the code from the CAPTCHA image in `CaptchaText`. Use **New CAPTCHA** to get a fresh code.
3. Leave `ParentId` empty for a top-level comment. To post a reply, enter the ID of its parent comment.
4. Optionally, attach one JPG, JPEG, PNG or GIF file up to 10 MB, or one TXT file up to 100 KB.
5. Click **Execute**. A successful request returns `201 Created`.

For formatted comments, close and nest tags correctly. Only `<a>` accepts
`href` and `title`. Link URLs must use HTTP or HTTPS and contain no login or
password. Write `&amp;` for `&` and `&lt;` for `<` in plain text.

## Project structure

| Project | Purpose |
| --- | --- |
| `MessageBoard.Api` | HTTP endpoints, Swagger, and logging |
| `MessageBoard.Application` | Comment and CAPTCHA services, file validation, and upload workflow |
| `MessageBoard.Domain` | Entities and shared limits |
| `MessageBoard.Infrastructure` | EF Core, SQL Server, Azure Blob Storage, image processing, and CAPTCHA rendering |
| `MessageBoard.Tests` | xUnit tests |

CAPTCHA images are generated with SkiaSharp. The project includes the Liberation Mono
font and its license, plus the SkiaSharp native package for Linux.

Run the tests from `backend`:

```powershell
dotnet test MessageBoard.slnx
```

See [Technical decisions](docs/DECISIONS.md) for details about validation,
data storage, and the CAPTCHA cache.
