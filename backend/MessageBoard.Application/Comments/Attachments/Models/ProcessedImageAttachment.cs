using System;
using System.Collections.Generic;
using System.Text;

namespace MessageBoard.Application.Comments.Attachments.Models
{
    public sealed record ProcessedImageAttachment(byte[] Content, string ContentType);


}
