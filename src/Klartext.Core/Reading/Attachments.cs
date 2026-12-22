using System.Xml.Linq;

namespace Klartext.Reading;

internal static class Attachments
{
    public static Attachment Create(string? id, string? description, XElement? file, string? url)
    {
        byte[]? content = null;
        if (file.Value() is { } base64)
        {
            try
            {
                content = Convert.FromBase64String(base64);
            }
            catch (FormatException)
            {
                // the invoice itself is fine, so a broken attachment should not hide it
            }
        }
        return new Attachment(file.Attr("filename") ?? id ?? "?", description, file.Attr("mimeCode"), content, url);
    }
}
