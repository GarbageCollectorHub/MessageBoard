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

## Try it in Swagger

Open [Swagger UI](https://localhost:7238/swagger).

1. Run `POST /api/captcha`. Copy `captchaId` and open `imageDataUrl` in a browser tab.
2. In the example for `POST /api/comments`, replace `captchaId` and enter the text
   from the image in `captchaText`. Leave `parentId` as `null` to post a top-level
   comment. A successful request returns `201 Created`.
3. Run `GET /api/comments` to check that your comment appears in the list.

For formatted comments, close and nest tags correctly. Only `<a>` accepts
`href` and `title`. Link URLs must use HTTP or HTTPS and contain no login or
password. Write `&amp;` for `&` and `&lt;` for `<` in plain text.

## Project structure

| Project | Purpose |
| --- | --- |
| `MessageBoard.Api` | HTTP endpoints, Swagger, and logging |
| `MessageBoard.Application` | Comment and CAPTCHA services, validation |
| `MessageBoard.Domain` | Entities and shared limits |
| `MessageBoard.Infrastructure` | EF Core, SQL Server, and CAPTCHA image rendering |
| `MessageBoard.Tests` | xUnit tests |

CAPTCHA images are generated with SkiaSharp. The project includes the Liberation Mono
font and its license, plus the SkiaSharp native package for Linux.

Run the tests from `backend`:

```powershell
dotnet test MessageBoard.slnx
```

See [Technical decisions](docs/DECISIONS.md) for details about validation,
data storage, and the CAPTCHA cache.