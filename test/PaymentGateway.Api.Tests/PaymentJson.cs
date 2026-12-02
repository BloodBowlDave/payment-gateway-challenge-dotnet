using System.Text.Json;
using System.Text.Json.Serialization;

namespace PaymentGateway.Api.Tests;

public static class PaymentJson
{
    // Accepts the status as either a string or a number, so deserialising never hides
    // how it was sent; AssertStatusSentAsString checks the wire format explicitly.
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task AssertStatusSentAsString(HttpResponseMessage response, string expected)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var status = json.RootElement.GetProperty("status");
        Assert.Equal(JsonValueKind.String, status.ValueKind);
        Assert.Equal(expected, status.GetString());
    }
}
