using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace SiteLedger.Api.Features.Exports;

public sealed class WhatsAppOptions
{
    public bool Enabled { get; set; }
    public string GraphApiVersion { get; set; } = string.Empty; // Set from your Meta App dashboard
    public string PhoneNumberId { get; set; } = string.Empty;
    public string AccessToken { get; set; } = string.Empty;
    public string DocumentTemplateName { get; set; } = "siteledger_document";
    public string TemplateLanguage { get; set; } = "en";
}

public sealed class WhatsAppCloudService(
    HttpClient http,
    IOptions<WhatsAppOptions> options)
{
    private readonly WhatsAppOptions _opt = options.Value;

    public bool IsConfigured =>
        _opt.Enabled &&
        !string.IsNullOrWhiteSpace(_opt.GraphApiVersion) &&
        !string.IsNullOrWhiteSpace(_opt.PhoneNumberId) &&
        !string.IsNullOrWhiteSpace(_opt.AccessToken);

    private string BaseUrl =>
        $"https://graph.facebook.com/{_opt.GraphApiVersion.Trim()}/{_opt.PhoneNumberId.Trim()}";

    public static string NormalizePhone(string raw)
    {
        var digits = new string(raw.Where(char.IsDigit).ToArray());
        if (digits.Length == 10) return $"91{digits}";
        if (digits.Length == 11 && digits.StartsWith('0')) return $"91{digits[1..]}";
        return digits;
    }

    public async Task<string> UploadPdfAsync(byte[] pdfBytes, string fileName, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/media");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opt.AccessToken);

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("whatsapp"), "messaging_product");
        form.Add(new StringContent("application/pdf"), "type");

        var fileContent = new ByteArrayContent(pdfBytes);
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("application/pdf");
        form.Add(fileContent, "file", fileName);
        req.Content = form;

        using var res = await http.SendAsync(req, ct);
        var body = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode)
            throw new InvalidOperationException($"WhatsApp media upload failed ({(int)res.StatusCode}): {body}");

        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("id").GetString()
            ?? throw new InvalidOperationException("WhatsApp media upload did not return a media id.");
    }

    public async Task SendDocumentTemplateAsync(
        string recipientRaw,
        string mediaId,
        string fileName,
        IReadOnlyList<string> bodyVariables,
        CancellationToken ct)
    {
        var to = NormalizePhone(recipientRaw);
        if (to.Length < 10)
            throw new ArgumentException("Provide a valid recipient mobile number.");

        var payload = new
        {
            messaging_product = "whatsapp",
            to,
            type = "template",
            template = new
            {
                name = _opt.DocumentTemplateName,
                language = new { code = _opt.TemplateLanguage },
                components = new object[]
                {
                    new
                    {
                        type = "header",
                        parameters = new object[]
                        {
                            new { type = "document", document = new { id = mediaId, filename = fileName } }
                        }
                    },
                    new
                    {
                        type = "body",
                        parameters = bodyVariables.Select(v => new { type = "text", text = v }).ToArray()
                    }
                }
            }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/messages");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opt.AccessToken);
        req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var res = await http.SendAsync(req, ct);
        var body = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode)
            throw new InvalidOperationException($"WhatsApp send failed ({(int)res.StatusCode}): {body}");
    }
}