using System.Buffers;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using Worktime.Application;
using Worktime.Domain.Errors;
using Worktime.Domain.Realizations;

namespace Worktime.Api.Http;

public enum JsonFieldType
{
    String,
    Int64,
}

public sealed class JsonObject(IReadOnlyDictionary<string, JsonElement> values)
{
    public string String(string name) =>
        values.TryGetValue(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

    public long Int64(string name) =>
        values.TryGetValue(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0;
}

public static class RequestInput
{
    public const int MaxJsonBytes = 1 << 20;
    public const int MaxUploadBytes = 5 << 20;

    private static readonly string[] PatchFields = ["planFrom", "planTo", "actualFrom", "actualTo", "comment"];

    private static AppError BadRequest(string field, string message) => AppError.Validation(ErrorCodes.InvalidBody, field, message);

    private static AppError InvalidJson(string detail) => BadRequest("", $"Niepoprawne ciało żądania JSON: {detail}.");

    public static async Task<JsonObject> ReadObject(HttpRequest request, IReadOnlyDictionary<string, JsonFieldType> fields)
    {
        var root = await ReadRootObject(request);
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (root is null)
        {
            return new JsonObject(values);
        }
        foreach (var property in root.Value.EnumerateObject())
        {
            var name = fields.Keys.FirstOrDefault(k => k == property.Name)
                ?? fields.Keys.FirstOrDefault(k => string.Equals(k, property.Name, StringComparison.OrdinalIgnoreCase))
                ?? throw InvalidJson($"json: unknown field {Quote.Of(property.Name)}");
            var value = property.Value;
            var acceptable = value.ValueKind == JsonValueKind.Null || fields[name] switch
            {
                JsonFieldType.String => value.ValueKind == JsonValueKind.String,
                JsonFieldType.Int64 => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
                _ => false,
            };
            if (!acceptable)
            {
                var target = fields[name] == JsonFieldType.String ? "string" : "int64";
                throw InvalidJson($"json: cannot unmarshal {Describe(value)} into field {name} of type {target}");
            }
            values[name] = value;
        }
        return new JsonObject(values);
    }

    public static async Task<EditInput> ReadPatch(HttpRequest request)
    {
        var root = await ReadRootObject(request);
        var raw = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (root is not null)
        {
            foreach (var property in root.Value.EnumerateObject())
            {
                raw[property.Name] = property.Value;
            }
        }
        foreach (var key in raw.Keys)
        {
            if (!PatchFields.Contains(key, StringComparer.Ordinal))
            {
                throw BadRequest(key, $"Nieznane pole {Quote.Of(key)}.");
            }
        }
        EditField Field(string name)
        {
            if (!raw.TryGetValue(name, out var v))
            {
                return EditField.Absent;
            }
            return v.ValueKind switch
            {
                JsonValueKind.Null => EditField.Set(""),
                JsonValueKind.String => EditField.Set(v.GetString()),
                _ => throw BadRequest(name, $"Pole {Quote.Of(name)} musi być tekstem albo null."),
            };
        }
        return new EditInput
        {
            PlanFrom = Field("planFrom"),
            PlanTo = Field("planTo"),
            ActualFrom = Field("actualFrom"),
            ActualTo = Field("actualTo"),
            Comment = Field("comment"),
        };
    }

    private static string Describe(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => "string",
        JsonValueKind.Number => "number",
        JsonValueKind.True or JsonValueKind.False => "bool",
        JsonValueKind.Array => "array",
        JsonValueKind.Object => "object",
        _ => "value",
    };

    private static async Task<JsonElement?> ReadRootObject(HttpRequest request)
    {
        var body = await ReadLimited(request.Body, MaxJsonBytes);
        if (body is null)
        {
            throw InvalidJson("http: request body too large");
        }
        JsonElement root;
        try
        {
            var reader = new Utf8JsonReader(body, new JsonReaderOptions { AllowMultipleValues = true });
            if (!reader.Read())
            {
                throw InvalidJson("EOF");
            }
            using var document = JsonDocument.ParseValue(ref reader);
            root = document.RootElement.Clone();
        }
        catch (JsonException e)
        {
            throw InvalidJson(e.Message.Split(" LineNumber", 2)[0].TrimEnd('.', ' '));
        }
        return root.ValueKind switch
        {
            JsonValueKind.Object => root,
            JsonValueKind.Null => null,
            _ => throw InvalidJson($"json: cannot unmarshal {Describe(root)} into object"),
        };
    }

    private static async Task<byte[]?> ReadLimited(Stream body, int limit)
    {
        using var buffer = new MemoryStream();
        var chunk = ArrayPool<byte>.Shared.Rent(81920);
        try
        {
            int read;
            while ((read = await body.ReadAsync(chunk)) > 0)
            {
                if (buffer.Length + read > limit)
                {
                    return null;
                }
                buffer.Write(chunk, 0, read);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(chunk);
        }
        return buffer.ToArray();
    }

    public static long PathId(string? raw, string what)
    {
        if (!long.TryParse(raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var id) || id <= 0)
        {
            throw AppError.NotFound(ErrorCodes.NotFound, "", $"{what} nie istnieje.");
        }
        return id;
    }

    public static string Query(HttpRequest request, string name)
    {
        var values = request.Query[name];
        return values.Count > 0 ? values[0] ?? "" : "";
    }

    public static bool? QueryBool(HttpRequest request, string name)
    {
        var v = Query(request, name);
        if (v.Length == 0)
        {
            return null;
        }
        return Hosting.GoBool.TryParse(v, out var b)
            ? b
            : throw BadRequest(name, $"Parametr {Quote.Of(name)} musi mieć wartość true albo false.");
    }

    public static long QueryInt64(HttpRequest request, string name)
    {
        var v = Query(request, name);
        if (v.Length == 0)
        {
            return 0;
        }
        return long.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n)
            ? n
            : throw BadRequest(name, $"Parametr {Quote.Of(name)} musi być liczbą.");
    }

    public static async Task<ImportFile> ReadUpload(HttpRequest request, string userLogin)
    {
        var missing = AppError.Validation(ErrorCodes.FileRequired, "file", "Wybierz plik CSV do importu (pole „file”).");
        var body = await ReadLimited(request.Body, MaxUploadBytes)
            ?? throw AppError.Validation(ErrorCodes.FileRequired, "file", "Plik jest za duży (limit 5 MB).");

        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var contentType) ||
            !string.Equals(contentType.MediaType.Value, "multipart/form-data", StringComparison.OrdinalIgnoreCase))
        {
            throw missing;
        }
        var boundary = HeaderUtilities.RemoveQuotes(contentType.Boundary).Value;
        if (string.IsNullOrEmpty(boundary))
        {
            throw missing;
        }
        try
        {
            var reader = new MultipartReader(boundary, new MemoryStream(body)) { BodyLengthLimit = MaxUploadBytes };
            while (await reader.ReadNextSectionAsync() is { } section)
            {
                if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition) ||
                    !disposition.DispositionType.Equals("form-data") ||
                    disposition.Name.Value?.Trim('"') != "file")
                {
                    continue;
                }
                var fileName = (disposition.FileNameStar.HasValue ? disposition.FileNameStar.Value : HeaderUtilities.RemoveQuotes(disposition.FileName).Value) ?? "";
                if (fileName.Length == 0)
                {
                    continue;
                }
                using var content = new MemoryStream();
                await section.Body.CopyToAsync(content);
                return new ImportFile(Path.GetFileName(fileName), userLogin, content.ToArray());
            }
        }
        catch (IOException)
        {
            throw missing;
        }
        catch (InvalidDataException)
        {
            throw missing;
        }
        throw missing;
    }
}
