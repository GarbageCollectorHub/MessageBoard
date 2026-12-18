# MessageBoard

MessageBoard is a .NET 10 Web API for a comment board with nested replies.
You can browse comments, open reply threads, and post as a guest.

## Features

- Browse top-level comments 25 at a time. Sort by name, email, or date.
  The newest comments come first by default.
- Open a thread to load up to 10 direct replies at a time, oldest first.
  Each reply can have replies of its own.
- Post a comment or reply with a single-use CAPTCHA. Each code expires after five minutes.
- CAPTCHA requests and comment submissions have separate rate limits per IP address.
  You can change these limits in the `RateLimiting` section of `appsettings.json`.
- Format comments with `<a>`, `<code>`, `<i>`, and `<strong>`.
- Attach one image or text file to a comment or reply.
- View images and download text files using the comment ID.

### Supported files

| Format | Maximum upload size | Details |
| --- | --- | --- |
| JPG, JPEG, PNG, GIF | 10 MB | Images are resized to fit within 320 × 240 pixels while keeping their aspect ratio. |
| TXT | 100 KB | UTF-8 with or without a BOM, or UTF-16 with a BOM. |

Smaller images keep their original dimensions. Animated GIFs keep their animation.
Images can have up to 100 frames and 25 million pixels in total across all frames.
The maximum width and height of an uploaded image are 8,192 pixels each.

Text files keep their original encoding.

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

Once the API is running, open [Swagger UI](https://localhost:7238/swagger)
to explore and test the endpoints. Swagger UI is available in Development mode.

### Local file storage

Start [Azurite](https://learn.microsoft.com/en-us/azure/storage/common/storage-install-azurite) before uploading or reading files locally.
From the `backend` directory, set the storage connection string:

```powershell
dotnet user-secrets set "ConnectionStrings:Attachments" "UseDevelopmentStorage=true" --project MessageBoard.Api
```

In Visual Studio, you can also open **Manage User Secrets** for `MessageBoard.Api` and add
`"Attachments": "UseDevelopmentStorage=true"` inside `ConnectionStrings`.

The API creates the `comment-attachments` container on the first upload if it does not exist.
You can read and post comments without files while Azurite is offline.


## Project structure

| Project | Purpose |
| --- | --- |
| `MessageBoard.Api` | HTTP endpoints, Swagger, and logging |
| `MessageBoard.Application` | Comment and CAPTCHA services, file validation, uploads, and downloads |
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
